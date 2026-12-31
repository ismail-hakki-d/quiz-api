namespace QuizPulse.Api.DTOs.Questions;

/// <summary>
/// Projection of a quiz question. <see cref="CorrectOptionIndex"/> is null for callers who are not the quiz owner or an Admin.
/// </summary>
/// <param name="Id">Unique question identifier.</param>
/// <param name="QuizId">Identifier of the parent quiz.</param>
/// <param name="Text">Question prompt text.</param>
/// <param name="Options">Ordered list of answer choices.</param>
/// <param name="CorrectOptionIndex">Zero-based correct answer index, or <c>null</c> when hidden from non-owners.</param>
/// <param name="TimeLimitSeconds">Answer time limit in seconds.</param>
/// <param name="BasePoints">Maximum base points awarded for the question.</param>
/// <param name="OrderIndex">Zero-based display position within the quiz.</param>
public sealed record QuestionResponse(
    Guid Id,
    Guid QuizId,
    string Text,
    IReadOnlyList<string> Options,
    int? CorrectOptionIndex,
    int TimeLimitSeconds,
    int BasePoints,
    int OrderIndex);
