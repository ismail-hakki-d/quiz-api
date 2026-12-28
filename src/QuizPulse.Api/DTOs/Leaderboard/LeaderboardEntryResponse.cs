namespace QuizPulse.Api.DTOs.Leaderboard;

public sealed record LeaderboardEntryResponse(
    int Rank,
    Guid UserId,
    string Username,
    int TotalScore,
    int SessionsPlayed,
    int CorrectAnswers,
    int TotalAnswers,
    double AccuracyPercent,
    double AverageResponseTimeMs);
