using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using QuizPulse.Api.DTOs.Auth;
using QuizPulse.Api.Entities;
using QuizPulse.Api.Entities.Enums;
using QuizPulse.Api.Exceptions;
using QuizPulse.Api.Options;
using QuizPulse.Api.Services.Auth;
using QuizPulse.Api.Validators.Auth;
using QuizPulse.Tests.Helpers;

namespace QuizPulse.Tests.Auth;

public sealed class AuthValidationTests
{
    private const string ValidTestSigningKey = "test-only-signing-key-with-at-least-32-bytes!!";
    private readonly RegisterRequestValidator _registerValidator = new();
    private readonly LoginRequestValidator _loginValidator = new();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Player")]
    [InlineData("player")]
    [InlineData("Creator")]
    [InlineData("creator")]
    public void RegisterValidator_AllowsValidPayloadAndSelfRegistrationRoles(string? role)
    {
        var request = new RegisterRequest("ada_lovelace", "ada@example.com", "Strong#Pass1", role);

        var result = _registerValidator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("admin")]
    [InlineData("SuperAdmin")]
    public void RegisterValidator_RejectsPrivilegedOrUnknownRoles(string role)
    {
        var request = new RegisterRequest("ada_lovelace", "ada@example.com", "Strong#Pass1", role);

        var result = _registerValidator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(RegisterRequest.Role));
    }

    [Theory]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("user name")]
    [InlineData("bad!name")]
    public void RegisterValidator_RejectsInvalidUsernames(string username)
    {
        var request = new RegisterRequest(username, "ada@example.com", "Strong#Pass1", "Player");

        var result = _registerValidator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(RegisterRequest.Username));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("missing-domain@")]
    public void RegisterValidator_RejectsInvalidEmails(string email)
    {
        var request = new RegisterRequest("ada_lovelace", email, "Strong#Pass1", "Player");

        var result = _registerValidator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(RegisterRequest.Email));
    }

    [Theory]
    [InlineData("Short1!")]
    [InlineData("lowercase1!")]
    [InlineData("UPPERCASE1!")]
    [InlineData("NoDigitsHere!")]
    [InlineData("NoSpecialChar1")]
    public void RegisterValidator_RejectsWeakPasswords(string password)
    {
        var request = new RegisterRequest("ada_lovelace", "ada@example.com", password, "Player");

        var result = _registerValidator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(RegisterRequest.Password));
    }

    [Fact]
    public void LoginValidator_AcceptsValidCredentialsAndRejectsEmptyFields()
    {
        Assert.True(_loginValidator.Validate(new LoginRequest("ada@example.com", "AnyPass")).IsValid);

        var invalid = _loginValidator.Validate(new LoginRequest("", ""));
        Assert.False(invalid.IsValid);
        Assert.Contains(invalid.Errors, e => e.PropertyName == nameof(LoginRequest.EmailOrUsername));
        Assert.Contains(invalid.Errors, e => e.PropertyName == nameof(LoginRequest.Password));
    }

    [Fact]
    public void JwtTokenService_GeneratesExpectedClaimsAndExpiry()
    {
        var now = new DateTimeOffset(2026, 12, 31, 16, 0, 0, TimeSpan.Zero);
        var timeProvider = new FixedTimeProvider(now);
        var options = Options.Create(new JwtOptions
        {
            Issuer = "QuizPulse.Tests",
            Audience = "QuizPulse.Clients",
            SigningKey = ValidTestSigningKey,
            ExpiryMinutes = 45
        });
        var service = new JwtTokenService(options, timeProvider);
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "creator_ada",
            Email = "ada@example.com",
            Role = UserRole.Creator,
            CreatedAt = now
        };

        var result = service.GenerateToken(user);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(result.AccessToken);

        Assert.Equal(now.AddMinutes(45), result.ExpiresAt);
        Assert.Equal("QuizPulse.Tests", jwt.Issuer);
        Assert.Contains("QuizPulse.Clients", jwt.Audiences);
        Assert.Equal(user.Id.ToString(), jwt.Subject);
        Assert.Equal(user.Username, jwt.Claims.Single(c => c.Type == JwtRegisteredClaimNames.UniqueName).Value);
        Assert.Equal(user.Email, jwt.Claims.Single(c => c.Type == JwtRegisteredClaimNames.Email).Value);
        Assert.Equal(nameof(UserRole.Creator), jwt.Claims.Single(c => c.Type == JwtTokenService.RoleClaimType).Value);
        Assert.False(string.IsNullOrWhiteSpace(jwt.Id));
    }

    [Fact]
    public void JwtTokenService_ThrowsWhenSigningKeyIsTooShort()
    {
        var options = Options.Create(new JwtOptions
        {
            Issuer = "QuizPulse.Tests",
            Audience = "QuizPulse.Clients",
            SigningKey = "too-short-key",
            ExpiryMinutes = 30
        });
        var service = new JwtTokenService(options, new FixedTimeProvider(DateTimeOffset.UtcNow));
        var user = new User { Id = Guid.NewGuid(), Username = "ada", Email = "ada@example.com" };

        Assert.Throws<InvalidOperationException>(() => service.GenerateToken(user));
    }

    [Fact]
    public async Task AuthService_RegisterNormalizesFieldsAndRejectsDuplicatesAndAdminRole()
    {
        await using var dbContext = TestDbContextFactory.Create();
        var authService = CreateAuthService(dbContext);

        var created = await authService.RegisterAsync(
            new RegisterRequest("  Ada_Lovelace  ", "  ADA@Example.COM ", "Strong#Pass1", null));

        Assert.Equal("Bearer", created.TokenType);
        Assert.Equal("Ada_Lovelace", created.User.Username);
        Assert.Equal("ada@example.com", created.User.Email);
        Assert.Equal(nameof(UserRole.Player), created.User.Role);
        Assert.False(string.IsNullOrWhiteSpace(created.AccessToken));

        await Assert.ThrowsAsync<ConflictException>(() =>
            authService.RegisterAsync(new RegisterRequest("other_user", "ada@example.com", "Strong#Pass1", "Player")));

        await Assert.ThrowsAsync<ConflictException>(() =>
            authService.RegisterAsync(new RegisterRequest("ada_lovelace", "other@example.com", "Strong#Pass1", "Player")));

        await Assert.ThrowsAsync<BadRequestException>(() =>
            authService.RegisterAsync(new RegisterRequest("root_user", "root@example.com", "Strong#Pass1", "Admin")));
    }

    [Fact]
    public async Task AuthService_LoginAndGetProfile_EnforceCredentialsAndNotFound()
    {
        await using var dbContext = TestDbContextFactory.Create();
        var authService = CreateAuthService(dbContext);
        var registered = await authService.RegisterAsync(
            new RegisterRequest("grace_hopper", "grace@example.com", "Strong#Pass1", "Creator"));

        var loginByUsername = await authService.LoginAsync(new LoginRequest("GRACE_HOPPER", "Strong#Pass1"));
        Assert.Equal(registered.User.Id, loginByUsername.User.Id);

        var loginByEmail = await authService.LoginAsync(new LoginRequest("grace@example.com", "Strong#Pass1"));
        Assert.Equal(registered.User.Id, loginByEmail.User.Id);

        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            authService.LoginAsync(new LoginRequest("grace@example.com", "Wrong#Pass1")));

        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            authService.LoginAsync(new LoginRequest("unknown@example.com", "Strong#Pass1")));

        var profile = await authService.GetProfileAsync(registered.User.Id);
        Assert.Equal("Creator", profile.Role);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            authService.GetProfileAsync(Guid.NewGuid()));
    }

    private static AuthService CreateAuthService(QuizPulse.Api.Data.AppDbContext dbContext)
    {
        var timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 12, 31, 16, 0, 0, TimeSpan.Zero));
        var jwtOptions = Options.Create(new JwtOptions
        {
            Issuer = "QuizPulse.Tests",
            Audience = "QuizPulse.Clients",
            SigningKey = ValidTestSigningKey,
            ExpiryMinutes = 60
        });

        return new AuthService(
            dbContext,
            new PasswordHasher<User>(),
            new JwtTokenService(jwtOptions, timeProvider),
            timeProvider,
            NullLogger<AuthService>.Instance);
    }
}
