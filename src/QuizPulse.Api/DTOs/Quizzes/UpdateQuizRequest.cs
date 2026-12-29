namespace QuizPulse.Api.DTOs.Quizzes;

/// <summary>
/// Request payload for updating quiz metadata and replacing its tag associations.
/// </summary>
public sealed record UpdateQuizRequest(
    string Title,
    string? Description,
    string Difficulty,
    IReadOnlyList<int>? TagIds = null);
