using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using QuizPulse.Api.Data;
using QuizPulse.Api.Extensions;
using QuizPulse.Api.Health;

namespace QuizPulse.Tests.Security;

public sealed class HealthAndSecurityTests
{
    [Fact]
    public void ValidateAllowedOrigins_RejectsWildcardInProduction()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            SecurityServiceCollectionExtensions.ValidateAllowedOrigins(["*"], isProduction: true));

        Assert.Contains("forbidden in Production", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidateAllowedOrigins_RejectsMalformedUrl()
    {
        Assert.Throws<InvalidOperationException>(() =>
            SecurityServiceCollectionExtensions.ValidateAllowedOrigins(["not-a-valid-url"], isProduction: true));
    }

    [Fact]
    public void ValidateAllowedOrigins_NormalizesAndDeduplicatesValidHttpsOrigins()
    {
        var origins = SecurityServiceCollectionExtensions.ValidateAllowedOrigins(
            ["https://quizpulse.onrender.com/", "https://QUIZPULSE.ONRENDER.COM", "  https://app.quizpulse.dev/  "],
            isProduction: true);

        Assert.Equal(2, origins.Length);
        Assert.Contains("https://quizpulse.onrender.com", origins);
        Assert.Contains("https://app.quizpulse.dev", origins);
    }

    [Fact]
    public async Task PostgresHealthCheck_ReturnsHealthy_WhenDatabaseIsReachable()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: $"health-check-{Guid.NewGuid()}")
            .Options;

        await using var dbContext = new AppDbContext(options);
        var check = new PostgresHealthCheck(dbContext, NullLogger<PostgresHealthCheck>.Instance);

        var result = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Healthy, result.Status);
        Assert.True(result.Data.ContainsKey("latencyMs"));
    }
}
