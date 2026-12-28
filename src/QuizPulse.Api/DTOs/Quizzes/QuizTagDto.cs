namespace QuizPulse.Api.DTOs.Quizzes;

/// <summary>
/// Lightweight tag projection embedded in quiz responses.
/// </summary>
public sealed record QuizTagDto(int Id, string Name);
