namespace QuizPulse.Api.DTOs.Auth;

public sealed record RegisterRequest(
    string Username,
    string Email,
    string Password,
    string? Role = null);
