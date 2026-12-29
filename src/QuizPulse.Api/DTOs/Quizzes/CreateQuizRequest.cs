using QuizPulse.Api.Entities.Enums;

namespace QuizPulse.Api.DTOs.Quizzes;

/// <summary>
/// Request payload for creating a draft quiz with optional tag associations.
/// </summary>
public sealed record CreateQuizRequest(
    string Title,
    string? Description = null,
    string Difficulty = nameof(QuizDifficulty.Medium),
    IReadOnlyList<int>? TagIds = null);
