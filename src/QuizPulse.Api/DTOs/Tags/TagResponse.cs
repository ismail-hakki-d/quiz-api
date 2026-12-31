namespace QuizPulse.Api.DTOs.Tags;

/// <summary>
/// Represents a tag along with the number of quizzes associated with it.
/// </summary>
/// <param name="Id">Unique numeric tag identifier.</param>
/// <param name="Name">Display name of the tag.</param>
/// <param name="QuizCount">Total number of quizzes linked to this tag.</param>
public sealed record TagResponse(int Id, string Name, int QuizCount);
