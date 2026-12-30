namespace QuizPulse.Api.DTOs.Questions;

/// <summary>
/// Request payload for updating an existing question and optionally repositioning it within its quiz.
/// </summary>
public sealed record UpdateQuestionRequest(
    string Text,
    IReadOnlyList<string> Options,
    int CorrectOptionIndex,
    int TimeLimitSeconds,
    int BasePoints,
    int? OrderIndex = null);
