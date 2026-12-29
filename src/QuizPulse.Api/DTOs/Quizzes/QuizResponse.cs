namespace QuizPulse.Api.DTOs.Quizzes;

/// <summary>
/// Detailed projection of a quiz including creator info, tags, and question count.
/// </summary>
public sealed record QuizResponse(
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
