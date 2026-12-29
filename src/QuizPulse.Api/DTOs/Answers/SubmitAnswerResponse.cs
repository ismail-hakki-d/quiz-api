namespace QuizPulse.Api.DTOs.Answers;

/// <summary>
/// Result of a submitted answer including updated participant score and accuracy.
/// Intentionally omits CorrectOptionIndex so other players cannot infer the answer mid-round.
/// </summary>
public sealed record SubmitAnswerResponse(
    Guid AnswerId,
    Guid SessionId,
    Guid ParticipantId,
    Guid QuestionId,
    int SelectedOptionIndex,
    bool IsCorrect,
    int PointsAwarded,
    int ResponseTimeMs,
    int TotalScore,
    int CorrectCount,
    int AnsweredCount,
    double AccuracyPercent,
    DateTimeOffset AnsweredAt);
