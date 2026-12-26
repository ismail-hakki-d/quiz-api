namespace QuizPulse.Api.DTOs.Auth;

public sealed record UserProfileResponse(
    Guid Id,
    string Username,
    string Email,
    string Role,
    DateTimeOffset CreatedAt);
