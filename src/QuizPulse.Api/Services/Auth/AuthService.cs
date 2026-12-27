using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using QuizPulse.Api.Data;
using QuizPulse.Api.DTOs.Auth;
using QuizPulse.Api.Entities;
using QuizPulse.Api.Entities.Enums;
using QuizPulse.Api.Exceptions;

namespace QuizPulse.Api.Services.Auth;

public sealed class AuthService(
    AppDbContext dbContext,
    IPasswordHasher<User> passwordHasher,
    IJwtTokenService jwtTokenService,
    TimeProvider timeProvider,
    ILogger<AuthService> logger) : IAuthService
{
    private const string BearerTokenType = "Bearer";

    public async Task<AuthResponse> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var username = request.Username.Trim();
        var email = request.Email.Trim().ToLowerInvariant();
        var normalizedUsername = username.ToLowerInvariant();
        var role = ResolveSelfRegistrationRole(request.Role);

        var emailExists = await dbContext.Users
            .AsNoTracking()
            .AnyAsync(u => u.Email.ToLower() == email, cancellationToken);
        if (emailExists)
        {
            throw new ConflictException("An account with this email address already exists.");
        }

        var usernameExists = await dbContext.Users
            .AsNoTracking()
            .AnyAsync(u => u.Username.ToLower() == normalizedUsername, cancellationToken);
        if (usernameExists)
        {
            throw new ConflictException("This username is already taken.");
        }

        var user = new User
        {
            Username = username,
            Email = email,
            Role = role,
            CreatedAt = timeProvider.GetUtcNow()
        };

        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        dbContext.Users.Add(user);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException("An account with this username or email address already exists.");
        }

        var token = jwtTokenService.GenerateToken(user);

        logger.LogInformation("Registered new user {UserId} with role {Role}", user.Id, user.Role);

        return new AuthResponse(
            token.AccessToken,
            BearerTokenType,
            token.ExpiresAt,
            ToProfileResponse(user));
    }

    public async Task<AuthResponse> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var normalizedIdentifier = request.EmailOrUsername.Trim().ToLowerInvariant();

        var user = await dbContext.Users
            .FirstOrDefaultAsync(
                u => u.Email.ToLower() == normalizedIdentifier || u.Username.ToLower() == normalizedIdentifier,
                cancellationToken);

        if (user is null)
        {
            logger.LogWarning("Failed login attempt: account not found");
            throw new UnauthorizedException("Invalid credentials.");
        }

        var verificationResult = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verificationResult == PasswordVerificationResult.Failed)
        {
            logger.LogWarning("Failed login attempt for user {UserId}", user.Id);
            throw new UnauthorizedException("Invalid credentials.");
        }

        if (verificationResult == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var token = jwtTokenService.GenerateToken(user);

        logger.LogInformation("Authenticated user {UserId} successfully", user.Id);

        return new AuthResponse(
            token.AccessToken,
            BearerTokenType,
            token.ExpiresAt,
            ToProfileResponse(user));
    }

    public async Task<UserProfileResponse> GetProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
        {
            throw new NotFoundException("User profile was not found.");
        }

        return ToProfileResponse(user);
    }

    private static UserRole ResolveSelfRegistrationRole(string? requestedRole)
    {
        if (string.IsNullOrWhiteSpace(requestedRole))
        {
            return UserRole.Player;
        }

        var trimmed = requestedRole.Trim();
        if (string.Equals(trimmed, nameof(UserRole.Player), StringComparison.OrdinalIgnoreCase))
        {
            return UserRole.Player;
        }

        if (string.Equals(trimmed, nameof(UserRole.Creator), StringComparison.OrdinalIgnoreCase))
        {
            return UserRole.Creator;
        }

        throw new BadRequestException($"Role must be either '{nameof(UserRole.Player)}' or '{nameof(UserRole.Creator)}'.");
    }

    private static UserProfileResponse ToProfileResponse(User user)
    {
        return new UserProfileResponse(
            user.Id,
            user.Username,
            user.Email,
            user.Role.ToString(),
            user.CreatedAt);
    }
}
