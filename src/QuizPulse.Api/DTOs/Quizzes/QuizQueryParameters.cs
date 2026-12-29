namespace QuizPulse.Api.DTOs.Quizzes;

/// <summary>
/// Query string parameters for searching, filtering, sorting, and paginating quizzes.
/// </summary>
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
