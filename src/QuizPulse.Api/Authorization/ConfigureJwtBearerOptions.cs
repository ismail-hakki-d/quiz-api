using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using QuizPulse.Api.Hubs;
using QuizPulse.Api.Options;
using QuizPulse.Api.Services.Auth;

namespace QuizPulse.Api.Authorization;

public sealed class ConfigureJwtBearerOptions(
    IOptions<JwtOptions> jwtOptionsAccessor,
    IHostEnvironment environment,
    ILogger<ConfigureJwtBearerOptions> logger) : IConfigureNamedOptions<JwtBearerOptions>
{
    private const int MinimumKeyLengthBytes = 32;
    private const string UnauthorizedTypeUri = "https://tools.ietf.org/html/rfc9110#section-15.5.2";
    private const string ForbiddenTypeUri = "https://tools.ietf.org/html/rfc9110#section-15.5.4";

    public void Configure(string? name, JwtBearerOptions options)
    {
        if (!string.Equals(name, JwtBearerDefaults.AuthenticationScheme, StringComparison.Ordinal))
        {
            return;
        }

        Configure(options);
    }

    public void Configure(JwtBearerOptions options)
    {
        var jwtOptions = jwtOptionsAccessor.Value;
        var keyBytes = Encoding.UTF8.GetBytes(jwtOptions.SigningKey);
        SecurityKey? signingKey = null;

        if (string.IsNullOrWhiteSpace(jwtOptions.SigningKey) || keyBytes.Length < MinimumKeyLengthBytes)
        {
            logger.LogWarning(
                "Jwt:SigningKey is missing or shorter than {MinBytes} bytes; JWT Bearer authentication will reject tokens until configured.",
                MinimumKeyLengthBytes);
        }
        else
        {
            signingKey = new SymmetricSecurityKey(keyBytes);
        }

        options.RequireHttpsMetadata = !environment.IsDevelopment();
        options.SaveToken = false;
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            NameClaimType = JwtRegisteredClaimNames.UniqueName,
            RoleClaimType = JwtTokenService.RoleClaimType
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = HandleMessageReceivedAsync,
            OnChallenge = HandleChallengeAsync,
            OnForbidden = HandleForbiddenAsync
        };
    }

    private static Task HandleMessageReceivedAsync(MessageReceivedContext context)
    {
        // Only read query-string JWTs on SignalR hub paths so REST requests never put tokens in URLs/logs.
        if (string.IsNullOrEmpty(context.Request.Headers.Authorization) &&
            context.HttpContext.Request.Path.StartsWithSegments(HubRoutes.QuizHubPath, StringComparison.OrdinalIgnoreCase))
        {
            var accessToken = context.Request.Query[HubRoutes.AccessTokenQueryParam];
            if (!string.IsNullOrWhiteSpace(accessToken))
            {
                context.Token = accessToken;
            }
        }

        return Task.CompletedTask;
    }

    private static async Task HandleChallengeAsync(JwtBearerChallengeContext context)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.HandleResponse();

        var requestLogger = context.HttpContext.RequestServices
            .GetRequiredService<ILogger<ConfigureJwtBearerOptions>>();

        // Never log raw tokens, Authorization headers, or sensitive credentials.
        requestLogger.LogWarning(
            "Authentication challenge for {Method} {Path} (Reason: {FailureType}, TraceId: {TraceId})",
            context.Request.Method,
            context.Request.Path.Value,
            context.AuthenticateFailure?.GetType().Name ?? "MissingCredentials",
            context.HttpContext.TraceIdentifier);

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.Headers.WWWAuthenticate = context.AuthenticateFailure is not null
            ? "Bearer error=\"invalid_token\""
            : "Bearer";

        var problemDetailsService = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context.HttpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Unauthorized",
                Type = UnauthorizedTypeUri,
                Detail = "Authentication is required or the access token is invalid.",
                Instance = context.Request.Path.Value
            }
        });
    }

    private static async Task HandleForbiddenAsync(ForbiddenContext context)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        var requestLogger = context.HttpContext.RequestServices
            .GetRequiredService<ILogger<ConfigureJwtBearerOptions>>();

        requestLogger.LogWarning(
            "Authorization denied for {Method} {Path} (UserId: {UserId}, TraceId: {TraceId})",
            context.Request.Method,
            context.Request.Path.Value,
            context.Principal?.TryGetUserId(out var userId) == true ? userId : null,
            context.HttpContext.TraceIdentifier);

        context.Response.StatusCode = StatusCodes.Status403Forbidden;

        var problemDetailsService = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context.HttpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Forbidden",
                Type = ForbiddenTypeUri,
                Detail = "You do not have permission to access this resource.",
                Instance = context.Request.Path.Value
            }
        });
    }
}
