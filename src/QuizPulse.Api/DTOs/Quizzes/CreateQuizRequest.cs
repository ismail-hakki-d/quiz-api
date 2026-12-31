using QuizPulse.Api.Entities.Enums;

namespace QuizPulse.Api.DTOs.Quizzes;

/// <summary>
/// Request payload for creating a draft quiz with optional tag associations.
/// </summary>
/// <param name="Title">Quiz title (3–200 characters).</param>
/// <param name="Description">Optional summary description (up to 2000 characters).</param>
/// <param name="Difficulty">Difficulty level: <c>Easy</c>, <c>Medium</c>, or <c>Hard</c>.</param>
/// <param name="TagIds">Optional list of up to 10 distinct positive tag IDs.</param>
public sealed record CreateQuizRequest(
    string Title,
    string? Description = null,
    string Difficulty = nameof(QuizDifficulty.Medium),
    IReadOnlyList<int>? TagIds = null);
