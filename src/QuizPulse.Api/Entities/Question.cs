namespace QuizPulse.Api.Entities;

public class Question
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid QuizId { get; set; }

    public string Text { get; set; } = string.Empty;

    public string OptionsJson { get; set; } = "[]";

    public int CorrectOptionIndex { get; set; }

    public int TimeLimitSeconds { get; set; } = 30;

    public int BasePoints { get; set; } = 1000;

    public int OrderIndex { get; set; }

    public Quiz Quiz { get; set; } = null!;

    public ICollection<PlayerAnswer> PlayerAnswers { get; set; } = new List<PlayerAnswer>();
}
