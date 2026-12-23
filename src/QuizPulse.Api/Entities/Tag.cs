namespace QuizPulse.Api.Entities;

public class Tag
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public ICollection<QuizTag> QuizTags { get; set; } = new List<QuizTag>();
}
