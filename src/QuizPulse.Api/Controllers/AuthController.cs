using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using QuizPulse.Api.Authorization;
using QuizPulse.Api.DTOs.Auth;
using QuizPulse.Api.Options;
using QuizPulse.Api.Services.Auth;

namespace QuizPulse.Api.Controllers;

/// <summary>
/// Handles user registration, JWT authentication, and authenticated profile retrieval.
/// </summary>
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public sealed class AuthController(
    IAuthService authService,
    IValidator<RegisterRequest> registerValidator,
    IValidator<LoginRequest> loginValidator) : ControllerBase
{
    /// <summary>
    /// Registers a new Player or Creator account and returns a JWT access token.
    /// </summary>
    /// <param name="request">Account registration details. <c>Role</c> defaults to <c>Player</c>; <c>Admin</c> is forbidden.</param>
    /// <param name="cancellationToken">Cancellation token for the HTTP request.</param>
    /// <response code="201">Account created successfully; returns a signed JWT and user profile.</response>
    /// <response code="400">Validation failed for username, email, password, or role.</response>
    /// <response code="409">Email address or username is already registered.</response>
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingOptions.AuthPolicy)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AuthResponse>> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(registerValidator, request, cancellationToken);
        if (validationError is not null)
        {
            return validationError;
        }

        var response = await authService.RegisterAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetCurrentUser), null, response);
    }

    /// <summary>
    /// Authenticates a user with email or username and password, returning a JWT access token.
    /// </summary>
    /// <param name="request">User identifier (email or username) and password.</param>
    /// <param name="cancellationToken">Cancellation token for the HTTP request.</param>
    /// <response code="200">Authentication succeeded; returns a signed JWT and user profile.</response>
    /// <response code="400">Validation failed for missing or oversized credentials.</response>
    /// <response code="401">Credentials do not match any account.</response>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingOptions.AuthPolicy)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AuthResponse>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(loginValidator, request, cancellationToken);
        if (validationError is not null)
        {
            return validationError;
        }

        var response = await authService.LoginAsync(request, cancellationToken);
        return Ok(response);
    }

    /// <summary>
    /// Returns the profile of the currently authenticated user.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token for the HTTP request.</param>
    /// <response code="200">Returns the authenticated user's profile.</response>
    /// <response code="401">Missing, expired, or invalid JWT Bearer token.</response>
    /// <response code="404">Authenticated user account no longer exists.</response>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<UserProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserProfileResponse>> GetCurrentUser(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var profile = await authService.GetProfileAsync(userId, cancellationToken);
        return Ok(profile);
    }

    private async Task<ActionResult?> ValidateRequestAsync<T>(
        IValidator<T> validator,
        T request,
        CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(request, cancellationToken);
        if (result.IsValid)
        {
            return null;
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(error.PropertyName, error.ErrorMessage);
        }

        return ValidationProblem(ModelState);
    }
}
