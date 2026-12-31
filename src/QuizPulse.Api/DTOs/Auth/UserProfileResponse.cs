namespace QuizPulse.Api.DTOs.Auth;

/// <summary>
/// Public profile projection for an authenticated QuizPulse user.
/// </summary>
/// <param name="Id">Unique user identifier.</param>
/// <param name="Username">Unique display username.</param>
/// <param name="Email">Normalized email address.</param>
/// <param name="Role">Assigned authorization role (<c>Player</c>, <c>Creator</c>, or <c>Admin</c>).</param>
/// <param name="CreatedAt">UTC timestamp when the account was created.</param>
public sealed record UserProfileResponse(
    Guid Id,
    string Username,
    string Email,
    string Role,
    DateTimeOffset CreatedAt);
