namespace QuizPulse.Api.DTOs.Tags;

/// <summary>
/// Request payload for creating a new quiz tag.
/// </summary>
public sealed record CreateTagRequest(string Name);
