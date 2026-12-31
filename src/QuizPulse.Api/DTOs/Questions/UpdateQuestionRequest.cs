namespace QuizPulse.Api.DTOs.Questions;

/// <summary>
/// Request payload for updating an existing question and optionally repositioning it within its quiz.
/// </summary>
/// <param name="Text">Updated question prompt (3–1000 characters).</param>
/// <param name="Options">Updated list of 2–4 distinct, non-empty answer choices (max 300 characters each).</param>
/// <param name="CorrectOptionIndex">Zero-based index identifying the correct choice within <paramref name="Options"/>.</param>
/// <param name="TimeLimitSeconds">Answer time limit in seconds (5–300).</param>
/// <param name="BasePoints">Maximum base points awarded (100–10000).</param>
/// <param name="OrderIndex">Optional zero-based target position used to reorder questions seamlessly.</param>
public sealed record UpdateQuestionRequest(
    string Text,
    IReadOnlyList<string> Options,
    int CorrectOptionIndex,
    int TimeLimitSeconds,
    int BasePoints,
    int? OrderIndex = null);
