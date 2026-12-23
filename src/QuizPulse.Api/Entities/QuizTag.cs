namespace QuizPulse.Api.Entities;

public class QuizTag
{
    public Guid QuizId { get; set; }

    public Quiz Quiz { get; set; } = null!;

    public int TagId { get; set; }

    public Tag Tag { get; set; } = null!;
}
