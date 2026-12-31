namespace QuizPulse.Api.DTOs.Auth;

/// <summary>
/// Request payload for registering a new Player or Creator account.
/// </summary>
/// <param name="Username">Unique username (3–50 characters; letters, digits, <c>_</c>, <c>.</c>, <c>-</c>).</param>
/// <param name="Email">Unique valid email address (maximum 255 characters).</param>
/// <param name="Password">Strong password (8–128 characters with upper, lower, digit, and special character).</param>
/// <param name="Role">Optional self-registration role: <c>Player</c> (default) or <c>Creator</c>. <c>Admin</c> is rejected.</param>
public sealed record RegisterRequest(
    string Username,
    string Email,
    string Password,
    string? Role = null);
