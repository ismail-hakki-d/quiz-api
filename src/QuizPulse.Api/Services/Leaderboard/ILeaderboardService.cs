using QuizPulse.Api.DTOs.Leaderboard;

namespace QuizPulse.Api.Services.Leaderboard;

public interface ILeaderboardService
{
    Task<GlobalLeaderboardResponse> GetGlobalLeaderboardAsync(
        int top = 20,
        CancellationToken cancellationToken = default);

    Task<SessionScoreboardResponse> GetSessionScoreboardAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default);

    Task<PlayerStatsResponse> GetPlayerStatsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
