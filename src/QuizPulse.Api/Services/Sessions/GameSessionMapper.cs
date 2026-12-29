using System.Text.Json;
using QuizPulse.Api.DTOs.Sessions;
using QuizPulse.Api.Entities;
using QuizPulse.Api.Entities.Enums;

namespace QuizPulse.Api.Services.Sessions;

internal static class GameSessionMapper
{
    public static GameSessionResponse ToResponse(
        GameSession session,
        string quizTitle,
        string hostUsername,
        IReadOnlyList<Question> orderedQuestions,
        IReadOnlyList<SessionParticipant> participants)
    {
        ActiveQuestionResponse? currentQuestion = null;
        if (session.Status == SessionStatus.Active &&
            session.CurrentQuestionIdx >= 0 &&
            session.CurrentQuestionIdx < orderedQuestions.Count)
        {
            currentQuestion = ToActiveQuestionResponse(orderedQuestions[session.CurrentQuestionIdx]);
        }

        var participantResponses = participants
            .OrderByDescending(p => p.TotalScore)
            .ThenBy(p => p.JoinedAt)
            .Select(ToParticipantResponse)
            .ToArray();

        return new GameSessionResponse(
            Id: session.Id,
            QuizId: session.QuizId,
            QuizTitle: quizTitle,
            HostId: session.HostId,
            HostUsername: hostUsername,
            JoinCode: session.JoinCode,
            Status: session.Status,
            CurrentQuestionIdx: session.CurrentQuestionIdx,
            TotalQuestions: orderedQuestions.Count,
            CreatedAt: session.CreatedAt,
            StartedAt: session.StartedAt,
            EndedAt: session.EndedAt,
            RowVersion: session.RowVersion,
            CurrentQuestion: currentQuestion,
            Participants: participantResponses);
    }

    public static SessionParticipantResponse ToParticipantResponse(SessionParticipant participant)
    {
        return new SessionParticipantResponse(
            Id: participant.Id,
            UserId: participant.UserId,
            Username: participant.User.Username,
            TotalScore: participant.TotalScore,
            CorrectCount: participant.CorrectCount,
            JoinedAt: participant.JoinedAt);
    }

    public static ActiveQuestionResponse ToActiveQuestionResponse(Question question)
    {
        var options = ParseOptions(question.OptionsJson);

        // Intentionally omits CorrectOptionIndex so clients cannot inspect answers during live play.
        return new ActiveQuestionResponse(
            Id: question.Id,
            OrderIndex: question.OrderIndex,
            Text: question.Text,
            Options: options,
            TimeLimitSeconds: question.TimeLimitSeconds,
            BasePoints: question.BasePoints);
    }

    public static string NormalizeJoinCode(string joinCode) =>
        joinCode.Trim().ToUpperInvariant();

    internal static IReadOnlyList<string> ParseOptions(string optionsJson)
    {
        if (string.IsNullOrWhiteSpace(optionsJson))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<string[]>(optionsJson) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
