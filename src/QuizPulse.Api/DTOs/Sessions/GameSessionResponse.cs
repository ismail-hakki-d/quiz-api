using QuizPulse.Api.Entities.Enums;

namespace QuizPulse.Api.DTOs.Sessions;

public sealed record GameSessionResponse(
    Guid Id,
    Guid QuizId,
    string QuizTitle,
    Guid HostId,
    string HostUsername,
    string JoinCode,
    SessionStatus Status,
    int CurrentQuestionIdx,
    int TotalQuestions,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? EndedAt,
    uint RowVersion,
    ActiveQuestionResponse? CurrentQuestion,
    IReadOnlyList<SessionParticipantResponse> Participants);
