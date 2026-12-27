using QuizPulse.Api.Entities.Enums;

namespace QuizPulse.Api.DTOs.Sessions;

public sealed record GameSessionSummaryResponse(
    Guid Id,
    Guid QuizId,
    string QuizTitle,
    Guid HostId,
    string JoinCode,
    SessionStatus Status,
    int CurrentQuestionIdx,
    int TotalQuestions,
    int ParticipantCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? EndedAt,
    uint RowVersion);
