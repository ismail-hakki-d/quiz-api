namespace QuizPulse.Api.DTOs.Common;

/// <summary>
/// Represents a single page of items along with pagination metadata.
/// </summary>
public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages,
    bool HasPreviousPage,
    bool HasNextPage)
{
    public static PagedResult<T> Create(
        IReadOnlyList<T> items,
        int page,
        int pageSize,
        int totalCount)
    {
        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)pageSize);

        return new PagedResult<T>(
            items,
            page,
            pageSize,
            totalCount,
            totalPages,
            HasPreviousPage: page > 1 && totalPages > 0,
            HasNextPage: page < totalPages);
    }
}
