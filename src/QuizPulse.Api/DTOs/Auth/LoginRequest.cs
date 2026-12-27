namespace QuizPulse.Api.DTOs.Auth;

public sealed record LoginRequest(
    string EmailOrUsername,
    string Password);
