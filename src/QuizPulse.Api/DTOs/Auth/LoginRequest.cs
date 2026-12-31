namespace QuizPulse.Api.DTOs.Auth;

/// <summary>
/// Request payload for authenticating an existing user account.
/// </summary>
/// <param name="EmailOrUsername">Registered email address or username (case-insensitive).</param>
/// <param name="Password">Account password in plain text over HTTPS.</param>
public sealed record LoginRequest(
    string EmailOrUsername,
    string Password);
