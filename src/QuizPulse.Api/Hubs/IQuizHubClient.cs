using QuizPulse.Api.DTOs.Leaderboard;
using QuizPulse.Api.DTOs.Sessions;

namespace QuizPulse.Api.Hubs;

/// <summary>
/// Strongly-typed client contract for real-time SignalR quiz room notifications.
/// </summary>
public interface IQuizHubClient
{
    Task LobbyUpdated(GameSessionResponse session);

    Task ParticipantJoined(SessionParticipantResponse participant);

    Task SessionStateChanged(GameSessionResponse session);

    Task ActiveQuestionUpdated(ActiveQuestionResponse question, int questionIndex, int totalQuestions);

    Task ScoreboardUpdated(SessionScoreboardResponse scoreboard);

    Task SessionFinished(SessionScoreboardResponse finalScoreboard);
}
