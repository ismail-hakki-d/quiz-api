namespace QuizPulse.Api.DTOs.Quizzes;

/// <summary>
/// Request payload for publishing or unpublishing a quiz.
/// </summary>
public sealed record PublishQuizRequest(bool IsPublished);
