namespace QuizPulse.Api.DTOs.Questions;

/// <summary>
/// Projection of a quiz question. <see cref="CorrectOptionIndex"/> is null for callers who are not the quiz owner or an Admin.
/// </summary>
public sealed record QuestionResponse(
    Guid Id,
    Guid QuizId,
    string Text,
    IReadOnlyList<string> Options,
    int? CorrectOptionIndex,
    int TimeLimitSeconds,
    int BasePoints,
    int OrderIndex);
