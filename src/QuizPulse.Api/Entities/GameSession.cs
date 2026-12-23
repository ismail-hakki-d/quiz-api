using QuizPulse.Api.Entities.Enums;

namespace QuizPulse.Api.Entities;

public class GameSession
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid QuizId { get; set; }

    public Guid HostId { get; set; }

    public string JoinCode { get; set; } = string.Empty;

    public SessionStatus Status { get; set; } = SessionStatus.Waiting;

    public int CurrentQuestionIdx { get; set; } = -1;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? StartedAt { get; set; }

    public DateTimeOffset? EndedAt { get; set; }

    public uint RowVersion { get; set; }

    public Quiz Quiz { get; set; } = null!;

    public User Host { get; set; } = null!;

    public ICollection<SessionParticipant> Participants { get; set; } = new List<SessionParticipant>();
}
