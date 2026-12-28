namespace QuizPulse.Api.DTOs.Leaderboard;

public sealed record PlayerStatsResponse(
    Guid UserId,
    string Username,
    int? GlobalRank,
    int TotalScore,
    int SessionsPlayed,
    int FinishedSessionsPlayed,
    int Wins,
    int CorrectAnswers,
    int TotalAnswers,
    double AccuracyPercent,
    double AverageResponseTimeMs,
    int BestSessionScore,
    int HostedSessionsCount);
