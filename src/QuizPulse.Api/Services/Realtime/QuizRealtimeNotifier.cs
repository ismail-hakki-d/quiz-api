using Microsoft.AspNetCore.SignalR;
using QuizPulse.Api.DTOs.Leaderboard;
using QuizPulse.Api.DTOs.Sessions;
using QuizPulse.Api.Entities.Enums;
using QuizPulse.Api.Hubs;

namespace QuizPulse.Api.Services.Realtime;

public sealed class QuizRealtimeNotifier(
    IHubContext<QuizHub, IQuizHubClient> hubContext,
    ILogger<QuizRealtimeNotifier> logger) : IQuizRealtimeNotifier
{
    public Task NotifyParticipantJoinedAsync(
        string joinCode,
        SessionParticipantResponse participant,
        CancellationToken cancellationToken = default) =>
        SendBestEffortAsync(
            joinCode,
            nameof(IQuizHubClient.ParticipantJoined),
            group => group.ParticipantJoined(participant),
            cancellationToken);

    public async Task NotifySessionUpdatedAsync(
        GameSessionResponse session,
        CancellationToken cancellationToken = default)
    {
        await SendBestEffortAsync(
            session.JoinCode,
            nameof(IQuizHubClient.SessionStateChanged),
            group => group.SessionStateChanged(session),
            cancellationToken);

        if (session.Status == SessionStatus.Active && session.CurrentQuestion is not null)
        {
            await SendBestEffortAsync(
                session.JoinCode,
                nameof(IQuizHubClient.ActiveQuestionUpdated),
                group => group.ActiveQuestionUpdated(
                    session.CurrentQuestion,
                    session.CurrentQuestionIdx,
                    session.TotalQuestions),
                cancellationToken);
        }
    }

    public Task NotifyScoreboardUpdatedAsync(
        string joinCode,
        SessionScoreboardResponse scoreboard,
        CancellationToken cancellationToken = default) =>
        SendBestEffortAsync(
            joinCode,
            nameof(IQuizHubClient.ScoreboardUpdated),
            group => group.ScoreboardUpdated(scoreboard),
            cancellationToken);

    public Task NotifySessionFinishedAsync(
        string joinCode,
        SessionScoreboardResponse finalScoreboard,
        CancellationToken cancellationToken = default) =>
        SendBestEffortAsync(
            joinCode,
            nameof(IQuizHubClient.SessionFinished),
            group => group.SessionFinished(finalScoreboard),
            cancellationToken);

    private async Task SendBestEffortAsync(
        string joinCode,
        string eventName,
        Func<IQuizHubClient, Task> sendAction,
        CancellationToken cancellationToken)
    {
        var groupName = QuizHub.GetRoomGroupName(joinCode);
        try
        {
            await sendAction(hubContext.Clients.Group(groupName));
            logger.LogDebug("Broadcasted {EventName} to SignalR room {GroupName}.", eventName, groupName);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogDebug("SignalR broadcast {EventName} cancelled for room {GroupName}.", eventName, groupName);
        }
        catch (Exception ex)
        {
            // Committed DB state remains authoritative; transport errors must not roll back or fail REST calls.
            logger.LogWarning(
                ex,
                "Failed to broadcast SignalR event {EventName} to room {GroupName}.",
                eventName,
                groupName);
        }
    }
}
