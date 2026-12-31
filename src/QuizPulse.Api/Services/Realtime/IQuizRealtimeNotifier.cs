using QuizPulse.Api.DTOs.Leaderboard;
using QuizPulse.Api.DTOs.Sessions;

namespace QuizPulse.Api.Services.Realtime;

/// <summary>
/// Broadcasts live session events to SignalR room groups after database commits succeed.
/// </summary>
public interface IQuizRealtimeNotifier
{
    Task NotifyParticipantJoinedAsync(
        string joinCode,
        SessionParticipantResponse participant,
        CancellationToken cancellationToken = default);

    Task NotifySessionUpdatedAsync(
        GameSessionResponse session,
        CancellationToken cancellationToken = default);

    Task NotifyScoreboardUpdatedAsync(
        string joinCode,
        SessionScoreboardResponse scoreboard,
        CancellationToken cancellationToken = default);

    Task NotifySessionFinishedAsync(
        string joinCode,
        SessionScoreboardResponse finalScoreboard,
        CancellationToken cancellationToken = default);
}
