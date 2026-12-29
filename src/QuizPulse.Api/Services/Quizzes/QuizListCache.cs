using System.Globalization;
using Microsoft.Extensions.Caching.Memory;
using QuizPulse.Api.DTOs.Common;
using QuizPulse.Api.DTOs.Quizzes;

namespace QuizPulse.Api.Services.Quizzes;

public sealed class QuizListCache(
    IMemoryCache memoryCache,
    ILogger<QuizListCache> logger) : IQuizListCache
{
    private static readonly TimeSpan AbsoluteExpiration = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan SlidingExpiration = TimeSpan.FromSeconds(45);

    private long _version;

    public async Task<PagedResult<QuizSummaryResponse>> GetOrCreateAsync(
        QuizQueryParameters query,
        Func<CancellationToken, Task<PagedResult<QuizSummaryResponse>>> factory,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(factory);

        var version = Interlocked.Read(ref _version);
        var key = BuildKey(version, query);

        if (memoryCache.TryGetValue(key, out PagedResult<QuizSummaryResponse>? cached) && cached is not null)
        {
            logger.LogDebug("Public quiz list cache hit (key: {CacheKey})", key);
            return cached;
        }

        logger.LogDebug("Public quiz list cache miss (key: {CacheKey})", key);
        var result = await factory(cancellationToken);

        // Skip caching if a write invalidated the cache while the query was in flight.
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
        logger.LogInformation("Invalidated public quiz list cache (version: {CacheVersion})", newVersion);
    }

    internal static string BuildKey(long version, QuizQueryParameters query)
    {
        static string Encode(string? value) =>
            Uri.EscapeDataString(value?.Trim().ToLowerInvariant() ?? string.Empty);

        var creator = query.CreatorId?.ToString("N") ?? string.Empty;
        var tagId = query.TagId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        var sortBy = query.SortBy?.Trim().ToLowerInvariant() switch
        {
            "title" => "title",
            "difficulty" => "difficulty",
            "questioncount" => "questioncount",
            _ => "createdat"
        };
        var sortDirection = string.Equals(query.SortDirection?.Trim(), "asc", StringComparison.OrdinalIgnoreCase)
            ? "asc"
            : "desc";

        return $"quizzes:list:v{version}:s={Encode(query.Search)}&d={Encode(query.Difficulty)}&tid={tagId}&t={Encode(query.Tag)}&c={creator}&sb={sortBy}&sd={sortDirection}&p={query.Page}&ps={query.PageSize}";
    }
}
