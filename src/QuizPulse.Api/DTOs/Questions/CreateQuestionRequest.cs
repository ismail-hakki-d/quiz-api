namespace QuizPulse.Api.DTOs.Questions;

/// <summary>
/// Request payload for adding a question to a quiz.
/// </summary>
public sealed record CreateQuestionRequest(
    string Text,
    IReadOnlyList<string> Options,
    int CorrectOptionIndex,
    int TimeLimitSeconds = 30,
    int BasePoints = 1000,
    int? OrderIndex = null);
