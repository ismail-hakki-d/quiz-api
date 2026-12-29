using Microsoft.Extensions.Caching.Memory;
using QuizPulse.Api.DTOs.Leaderboard;

namespace QuizPulse.Api.Services.Leaderboard;

public sealed class LeaderboardCache(
    IMemoryCache memoryCache,
    ILogger<LeaderboardCache> logger) : ILeaderboardCache
{
    private static readonly TimeSpan AbsoluteExpiration = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan SlidingExpiration = TimeSpan.FromSeconds(45);

    private long _version;

    public async Task<GlobalLeaderboardResponse> GetOrCreateGlobalAsync(
        int limit,
        Func<CancellationToken, Task<GlobalLeaderboardResponse>> factory,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(factory);

        var version = Interlocked.Read(ref _version);
        var key = BuildGlobalKey(version, limit);

        if (memoryCache.TryGetValue(key, out GlobalLeaderboardResponse? cached) && cached is not null)
        {
            logger.LogDebug("Global leaderboard cache hit (key: {CacheKey})", key);
            return cached with { FromCache = true };
        }

        logger.LogDebug("Global leaderboard cache miss (key: {CacheKey})", key);
        var result = (await factory(cancellationToken)) with { FromCache = false };

        // Skip caching if a concurrent answer submission or session finish invalidated the version in flight.
        if (Interlocked.Read(ref _version) == version)
        {
            memoryCache.Set(key, result, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = AbsoluteExpiration,
                SlidingExpiration = SlidingExpiration
            });
        }

        return result;
    }

    public void Invalidate()
    {
        var newVersion = Interlocked.Increment(ref _version);
        logger.LogInformation("Invalidated global leaderboard cache (version: {CacheVersion})", newVersion);
    }

    internal static string BuildGlobalKey(long version, int limit) =>
        $"leaderboard:global:v{version}:top={limit}";
}
