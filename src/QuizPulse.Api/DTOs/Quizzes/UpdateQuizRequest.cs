namespace QuizPulse.Api.DTOs.Quizzes;

/// <summary>
/// Request payload for updating quiz metadata and replacing its tag associations.
/// </summary>
/// <param name="Title">Updated quiz title (3–200 characters).</param>
/// <param name="Description">Optional updated summary description (up to 2000 characters).</param>
/// <param name="Difficulty">Difficulty level: <c>Easy</c>, <c>Medium</c>, or <c>Hard</c>.</param>
/// <param name="TagIds">Replacement list of up to 10 distinct positive tag IDs.</param>
public sealed record UpdateQuizRequest(
    string Title,
    string? Description,
    string Difficulty,
    IReadOnlyList<int>? TagIds = null);
