namespace QuizPulse.Api.DTOs.Auth;

/// <summary>
/// Authentication response containing the issued JWT access token and authenticated user profile.
/// </summary>
/// <param name="AccessToken">Signed HS256 JWT access token.</param>
/// <param name="TokenType">Authentication scheme name (<c>Bearer</c>).</param>
/// <param name="ExpiresAt">UTC timestamp when the access token expires.</param>
/// <param name="User">Profile details for the authenticated account.</param>
public sealed record AuthResponse(
    string AccessToken,
    string TokenType,
    DateTimeOffset ExpiresAt,
    UserProfileResponse User);
