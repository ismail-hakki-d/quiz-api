using System.Security.Claims;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using QuizPulse.Api.Health;
using QuizPulse.Api.Options;

namespace QuizPulse.Api.Extensions;

public static class SecurityServiceCollectionExtensions
{
    private static readonly JsonSerializerOptions HealthJsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    /// <summary>
    /// Registers strongly-typed rate limiting options and built-in ASP.NET Core rate limiting policies
    /// returning RFC 9457 Problem Details responses on HTTP 429 rejections.
    /// </summary>
    public static IServiceCollection AddQuizPulseRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services
            .AddOptions<RateLimitingOptions>()
            .BindConfiguration(RateLimitingOptions.SectionName)
            .ValidateDataAnnotations();

        var rateOptions = configuration
            .GetSection(RateLimitingOptions.SectionName)
            .Get<RateLimitingOptions>() ?? new RateLimitingOptions();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.OnRejected = async (context, cancellationToken) =>
            {
                var httpContext = context.HttpContext;
                var retryAfterSeconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                    ? Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds))
                    : (int?)null;

                if (retryAfterSeconds.HasValue)
                {
                    httpContext.Response.Headers.RetryAfter = retryAfterSeconds.Value.ToString();
                }

                var problemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too Many Requests",
                    Type = "https://tools.ietf.org/html/rfc9110#section-15.5.29",
                    Detail = retryAfterSeconds.HasValue
                        ? $"Rate limit exceeded. Please retry after {retryAfterSeconds.Value} seconds."
                        : "Rate limit exceeded. Please wait before sending additional requests.",
                    Instance = httpContext.Request.Path.Value
                };
                problemDetails.Extensions["traceId"] = httpContext.TraceIdentifier;

                httpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                httpContext.Response.ContentType = "application/problem+json";
                await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
            };

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            {
                var partitionKey = ResolveClientIp(httpContext);
                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = rateOptions.GlobalPermitLimit,
                    Window = TimeSpan.FromSeconds(rateOptions.GlobalWindowSeconds),
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
            });

            options.AddPolicy(RateLimitingOptions.AuthPolicy, httpContext =>
            {
                var partitionKey = $"auth:{ResolveClientIp(httpContext)}";
                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = rateOptions.AuthPermitLimit,
                    Window = TimeSpan.FromSeconds(rateOptions.AuthWindowSeconds),
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
            });

            options.AddPolicy(RateLimitingOptions.AnswerPolicy, httpContext =>
            {
                var userId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
                             ?? httpContext.User.FindFirstValue("sub");
                var partitionKey = !string.IsNullOrWhiteSpace(userId)
                    ? $"ans:user:{userId}"
                    : $"ans:ip:{ResolveClientIp(httpContext)}";

                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = rateOptions.AnswerPermitLimit,
                    Window = TimeSpan.FromSeconds(rateOptions.AnswerWindowSeconds),
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
            });
        });

        return services;
    }

    /// <summary>
    /// Configures restricted CORS with strict production validation (disallowing wildcards in Production).
    /// </summary>
    public static IServiceCollection AddQuizPulseCors(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services
            .AddOptions<CorsOptions>()
            .BindConfiguration(CorsOptions.SectionName);

        var corsOptions = configuration
            .GetSection(CorsOptions.SectionName)
            .Get<CorsOptions>() ?? new CorsOptions();

        var sanitizedOrigins = ValidateAllowedOrigins(corsOptions.AllowedOrigins, environment.IsProduction());

        services.AddCors(options =>
        {
            options.AddPolicy(CorsOptions.PolicyName, policy =>
            {
                if (sanitizedOrigins.Length > 0)
                {
                    policy.WithOrigins(sanitizedOrigins)
                        .AllowAnyHeader()
                        .AllowAnyMethod()
                        .AllowCredentials();
                }
            });
        });

        return services;
    }

    /// <summary>
    /// Validates configured CORS origins and blocks wildcard origins in Production.
    /// </summary>
    public static string[] ValidateAllowedOrigins(IEnumerable<string>? origins, bool isProduction)
    {
        var cleaned = (origins ?? [])
            .Where(o => !string.IsNullOrWhiteSpace(o))
            .Select(o => o.Trim().TrimEnd('/'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        foreach (var origin in cleaned)
        {
            if (origin == "*" || origin.Contains('*', StringComparison.Ordinal))
            {
                if (isProduction)
                {
                    throw new InvalidOperationException(
                        "Wildcard CORS origins ('*') are forbidden in Production. Specify explicit origin URLs in Cors:AllowedOrigins.");
                }

                continue;
            }

            if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new InvalidOperationException(
                    $"Invalid CORS origin '{origin}'. Origins must be absolute HTTP or HTTPS URLs.");
            }
        }

        return cleaned;
    }

    /// <summary>
    /// Configures reverse-proxy forwarded headers (for Render/Docker TLS termination) and HSTS defaults.
    /// </summary>
    public static IServiceCollection AddQuizPulseProxyAndTransportSecurity(this IServiceCollection services)
    {
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        services.AddHsts(options =>
        {
            options.Preload = true;
            options.IncludeSubDomains = true;
            options.MaxAge = TimeSpan.FromDays(365);
        });

        return services;
    }

    /// <summary>
    /// Registers API liveness and PostgreSQL readiness health checks.
    /// </summary>
    public static IServiceCollection AddQuizPulseHealthChecks(this IServiceCollection services)
    {
        services
            .AddHealthChecks()
            .AddCheck<PostgresHealthCheck>(PostgresHealthCheck.CheckName, tags: ["ready", "db"]);

        return services;
    }

    /// <summary>
    /// Maps /health (readiness including PostgreSQL) and /health/live (process liveness) endpoints.
    /// </summary>
    public static IEndpointRouteBuilder MapQuizPulseHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHealthChecks("/health", new HealthCheckOptions
        {
            ResponseWriter = WriteHealthResponseAsync
        }).DisableRateLimiting();

        endpoints.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = WriteHealthResponseAsync
        }).DisableRateLimiting();

        return endpoints;
    }

    private static Task WriteHealthResponseAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json; charset=utf-8";

        var payload = new
        {
            status = report.Status.ToString(),
            timestampUtc = DateTimeOffset.UtcNow,
            totalDurationMs = Math.Round(report.TotalDuration.TotalMilliseconds, 2),
            checks = report.Entries.Select(entry => new
            {
                name = entry.Key,
                status = entry.Value.Status.ToString(),
                durationMs = Math.Round(entry.Value.Duration.TotalMilliseconds, 2),
                description = entry.Value.Description,
                data = entry.Value.Data
            })
        };

        return context.Response.WriteAsync(JsonSerializer.Serialize(payload, HealthJsonOptions));
    }

    private static string ResolveClientIp(HttpContext httpContext)
        => httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
