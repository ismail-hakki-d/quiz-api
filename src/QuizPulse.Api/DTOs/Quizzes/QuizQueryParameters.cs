namespace QuizPulse.Api.DTOs.Quizzes;

/// <summary>
/// Query string parameters for searching, filtering, sorting, and paginating quizzes.
/// </summary>
/// <param name="Search">Optional case-insensitive substring match against title or description.</param>
/// <param name="Difficulty">Optional difficulty filter (<c>Easy</c>, <c>Medium</c>, or <c>Hard</c>).</param>
/// <param name="TagId">Optional positive tag ID filter.</param>
/// <param name="Tag">Optional tag name filter (case-insensitive).</param>
/// <param name="CreatorId">Optional filter by creator user ID.</param>
/// <param name="IsPublished">Optional publish state filter (drafts are visible only to their owner or an Admin).</param>
/// <param name="SortBy">Sort field: <c>createdAt</c>, <c>title</c>, <c>difficulty</c>, or <c>questionCount</c>.</param>
/// <param name="SortDirection">Sort direction: <c>asc</c> or <c>desc</c>.</param>
/// <param name="Page">1-based page number (minimum 1).</param>
/// <param name="PageSize">Items per page (1–50).</param>
public sealed record QuizQueryParameters(
    string? Search = null,
    string? Difficulty = null,
    int? TagId = null,
    string? Tag = null,
    Guid? CreatorId = null,
    bool? IsPublished = null,
    string SortBy = "createdAt",
    string SortDirection = "desc",
    int Page = 1,
    int PageSize = 10);
