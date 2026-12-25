namespace QuizPulse.Api.Entities;

public class PlayerAnswer
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ParticipantId { get; set; }

    public Guid QuestionId { get; set; }

    public int SelectedOptionIndex { get; set; }

    public bool IsCorrect { get; set; }

    public int ResponseTimeMs { get; set; }

    public int Points { get; set; }

    public DateTimeOffset AnsweredAt { get; set; } = DateTimeOffset.UtcNow;

    public SessionParticipant Participant { get; set; } = null!;

    public Question Question { get; set; } = null!;
}
