namespace QuizPulse.Api.Entities;

public class SessionParticipant
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid SessionId { get; set; }

    public Guid UserId { get; set; }

    public int TotalScore { get; set; }

    public int CorrectCount { get; set; }

    public DateTimeOffset JoinedAt { get; set; } = DateTimeOffset.UtcNow;

    public GameSession Session { get; set; } = null!;

    public User User { get; set; } = null!;

    public ICollection<PlayerAnswer> Answers { get; set; } = new List<PlayerAnswer>();
}
