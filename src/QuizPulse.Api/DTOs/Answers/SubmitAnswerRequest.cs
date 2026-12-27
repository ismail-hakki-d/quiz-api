namespace QuizPulse.Api.DTOs.Answers;

public sealed record SubmitAnswerRequest(
    Guid QuestionId,
    int SelectedOptionIndex,
    int ResponseTimeMs);
