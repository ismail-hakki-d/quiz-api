namespace QuizPulse.Api.DTOs.Tags;

/// <summary>
/// Represents a tag along with the number of quizzes associated with it.
/// </summary>
public sealed record TagResponse(int Id, string Name, int QuizCount);
