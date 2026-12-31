namespace QuizPulse.Api.DTOs.Tags;

/// <summary>
/// Request payload for creating a new quiz tag.
/// </summary>
/// <param name="Name">Unique tag name (2–64 characters; supports letters, digits, spaces, <c>#</c>, <c>+</c>, <c>.</c>, <c>-</c>).</param>
public sealed record CreateTagRequest(string Name);
