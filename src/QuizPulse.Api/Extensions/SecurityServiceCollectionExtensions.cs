using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using QuizPulse.Api.Options;

namespace QuizPulse.Api.Extensions;

public static class SecurityServiceCollectionExtensions
{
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

    private static string ResolveClientIp(HttpContext httpContext)
        => httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
