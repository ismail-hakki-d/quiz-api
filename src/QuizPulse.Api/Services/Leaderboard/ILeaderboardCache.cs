using QuizPulse.Api.DTOs.Leaderboard;

namespace QuizPulse.Api.Services.Leaderboard;

/// <summary>
/// Caches global leaderboard responses with atomic versioned invalidation.
/// Mirrors the versioned IMemoryCache pattern used by IQuizListCache.
/// </summary>
public interface ILeaderboardCache
{
    Task<GlobalLeaderboardResponse> GetOrCreateGlobalAsync(
        int limit,
        Func<CancellationToken, Task<GlobalLeaderboardResponse>> factory,
        CancellationToken cancellationToken = default);

    void Invalidate();
}
