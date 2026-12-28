namespace QuizPulse.Api.DTOs.Quizzes;

/// <summary>
/// Summary projection of a quiz returned in paginated listing endpoints.
/// </summary>
public sealed record QuizSummaryResponse(
    Guid Id,
    Guid CreatorId,
    string CreatorUsername,
    string Title,
    string? Description,
    string Difficulty,
    bool IsPublished,
    int QuestionCount,
    IReadOnlyList<QuizTagDto> Tags,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);
