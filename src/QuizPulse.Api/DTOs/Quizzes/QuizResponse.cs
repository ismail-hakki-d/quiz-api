namespace QuizPulse.Api.DTOs.Quizzes;

/// <summary>
/// Detailed projection of a quiz including creator info, tags, and question count.
/// </summary>
/// <param name="Id">Unique quiz identifier.</param>
/// <param name="CreatorId">Identifier of the user who created the quiz.</param>
/// <param name="CreatorUsername">Display username of the quiz creator.</param>
/// <param name="Title">Quiz title.</param>
/// <param name="Description">Optional quiz description.</param>
/// <param name="Difficulty">Difficulty name (<c>Easy</c>, <c>Medium</c>, or <c>Hard</c>).</param>
/// <param name="IsPublished">Indicates whether the quiz is publicly published.</param>
/// <param name="QuestionCount">Total number of questions currently in the quiz.</param>
/// <param name="Tags">Alphabetically ordered tag projections attached to the quiz.</param>
/// <param name="CreatedAt">UTC timestamp when the quiz was created.</param>
/// <param name="UpdatedAt">UTC timestamp of the last update, if modified.</param>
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
