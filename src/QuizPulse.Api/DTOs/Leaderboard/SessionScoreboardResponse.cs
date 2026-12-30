using QuizPulse.Api.Entities.Enums;

namespace QuizPulse.Api.DTOs.Leaderboard;

public sealed record SessionScoreboardResponse(
    Guid SessionId,
    Guid QuizId,
    string QuizTitle,
    string JoinCode,
    SessionStatus Status,
    int TotalQuestions,
    DateTimeOffset? StartedAt,
    DateTimeOffset? EndedAt,
    DateTimeOffset GeneratedAt,
    IReadOnlyList<SessionScoreboardEntryResponse> Entries);
