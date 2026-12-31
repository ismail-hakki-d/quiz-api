namespace QuizPulse.Api.DTOs.Quizzes;

/// <summary>
/// Request payload for publishing or unpublishing a quiz.
/// </summary>
/// <param name="IsPublished"><c>true</c> to publish (requires at least one question); <c>false</c> to return to draft.</param>
public sealed record PublishQuizRequest(bool IsPublished);
