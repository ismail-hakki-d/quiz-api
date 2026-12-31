namespace QuizPulse.Api.DTOs.Questions;

/// <summary>
/// Request payload for adding a question to a quiz.
/// </summary>
/// <param name="Text">Question prompt (3–1000 characters).</param>
/// <param name="Options">List of 2–4 distinct, non-empty answer choices (max 300 characters each).</param>
/// <param name="CorrectOptionIndex">Zero-based index identifying the correct choice within <paramref name="Options"/>.</param>
/// <param name="TimeLimitSeconds">Answer time limit in seconds (5–300; defaults to 30).</param>
/// <param name="BasePoints">Maximum base points awarded before speed bonus (100–10000; defaults to 1000).</param>
/// <param name="OrderIndex">Optional zero-based insertion position (clamped to the current question count).</param>
public sealed record CreateQuestionRequest(
    string Text,
    IReadOnlyList<string> Options,
    int CorrectOptionIndex,
    int TimeLimitSeconds = 30,
    int BasePoints = 1000,
    int? OrderIndex = null);
