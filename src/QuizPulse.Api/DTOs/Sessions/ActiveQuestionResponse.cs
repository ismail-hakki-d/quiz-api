namespace QuizPulse.Api.DTOs.Sessions;

/// <summary>
/// Active question snapshot sent to session clients without exposing the correct option index.
/// </summary>
public sealed record ActiveQuestionResponse(
    Guid Id,
    int OrderIndex,
    string Text,
    IReadOnlyList<string> Options,
    int TimeLimitSeconds,
    int BasePoints);
