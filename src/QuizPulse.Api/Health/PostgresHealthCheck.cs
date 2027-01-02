using System.Diagnostics;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using QuizPulse.Api.Data;

namespace QuizPulse.Api.Health;

/// <summary>
/// Readiness health check that verifies PostgreSQL connectivity through EF Core without leaking credentials.
/// </summary>
public sealed class PostgresHealthCheck(
    AppDbContext dbContext,
    ILogger<PostgresHealthCheck> logger) : IHealthCheck
{
    public const string CheckName = "postgresql";

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
            stopwatch.Stop();

            var data = new Dictionary<string, object>
            {
                ["latencyMs"] = Math.Round(stopwatch.Elapsed.TotalMilliseconds, 2)
            };

            if (canConnect)
            {
                return HealthCheckResult.Healthy("Database connection succeeded.", data);
            }

            logger.LogWarning("Database health check could not connect to PostgreSQL after {LatencyMs}ms.", data["latencyMs"]);
            return HealthCheckResult.Unhealthy("Database is unreachable.", data: data);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            stopwatch.Stop();
            logger.LogError(ex, "Database health check failed after {LatencyMs}ms.", Math.Round(stopwatch.Elapsed.TotalMilliseconds, 2));

            return HealthCheckResult.Unhealthy(
                "Database connectivity check failed.",
                data: new Dictionary<string, object>
                {
                    ["latencyMs"] = Math.Round(stopwatch.Elapsed.TotalMilliseconds, 2)
                });
        }
    }
}
