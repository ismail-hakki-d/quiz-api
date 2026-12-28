namespace QuizPulse.Api.DTOs.Leaderboard;

public sealed record GlobalLeaderboardResponse(
    int Limit,
    DateTimeOffset GeneratedAt,
    bool FromCache,
    IReadOnlyList<LeaderboardEntryResponse> Entries);
