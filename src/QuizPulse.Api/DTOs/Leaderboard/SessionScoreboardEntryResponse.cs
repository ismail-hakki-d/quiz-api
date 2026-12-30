namespace QuizPulse.Api.DTOs.Leaderboard;

public sealed record SessionScoreboardEntryResponse(
    int Rank,
    Guid ParticipantId,
    Guid UserId,
    string Username,
    int TotalScore,
    int CorrectCount,
    int AnsweredCount,
    double AccuracyPercent,
    double AverageResponseTimeMs,
    DateTimeOffset JoinedAt);
