using QuizPulse.Api.Entities.Enums;

namespace QuizPulse.Api.Entities;

public class Quiz
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid CreatorId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public QuizDifficulty Difficulty { get; set; } = QuizDifficulty.Medium;

    public bool IsPublished { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? UpdatedAt { get; set; }

    public User Creator { get; set; } = null!;

    public ICollection<Question> Questions { get; set; } = new List<Question>();

    public ICollection<QuizTag> QuizTags { get; set; } = new List<QuizTag>();

    public ICollection<GameSession> GameSessions { get; set; } = new List<GameSession>();
}
