namespace QuizPulse.Api.DTOs.Quizzes;

/// <summary>
/// Lightweight tag projection embedded in quiz responses.
/// </summary>
/// <param name="Id">Numeric tag identifier.</param>
/// <param name="Name">Display name of the tag.</param>
public sealed record QuizTagDto(int Id, string Name);
