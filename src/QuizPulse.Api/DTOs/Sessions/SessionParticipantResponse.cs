namespace QuizPulse.Api.DTOs.Sessions;

public sealed record SessionParticipantResponse(
    Guid Id,
    Guid UserId,
    string Username,
    int TotalScore,
    int CorrectCount,
    DateTimeOffset JoinedAt);
