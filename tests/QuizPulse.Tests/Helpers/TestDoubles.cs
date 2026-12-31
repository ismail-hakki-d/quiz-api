using Microsoft.EntityFrameworkCore;
using QuizPulse.Api.Data;
using QuizPulse.Api.DTOs.Common;
using QuizPulse.Api.DTOs.Quizzes;
using QuizPulse.Api.Services.Quizzes;

namespace QuizPulse.Tests.Helpers;

internal static class TestDbContextFactory
{
    public static AppDbContext Create(string? databaseName = null)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName ?? Guid.NewGuid().ToString("N"))
            .Options;

        return new AppDbContext(options);
    }
}

internal sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    private DateTimeOffset _utcNow = utcNow;

    public override DateTimeOffset GetUtcNow() => _utcNow;

    public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);
}

internal sealed class SpyQuizListCache : IQuizListCache
{
    public int GetOrCreateCalls { get; private set; }
    public int InvalidateCalls { get; private set; }

    public Task<PagedResult<QuizSummaryResponse>> GetOrCreateAsync(
        QuizQueryParameters query,
        Func<CancellationToken, Task<PagedResult<QuizSummaryResponse>>> factory,
        CancellationToken cancellationToken = default)
    {
        GetOrCreateCalls++;
        return factory(cancellationToken);
    }

    public void Invalidate() => InvalidateCalls++;
}
