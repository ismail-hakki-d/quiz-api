using QuizPulse.Api.Entities.Enums;

namespace QuizPulse.Api.Entities;

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Username { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.Player;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<Quiz> CreatedQuizzes { get; set; } = new List<Quiz>();

    public ICollection<GameSession> HostedSessions { get; set; } = new List<GameSession>();

    public ICollection<SessionParticipant> SessionParticipations { get; set; } = new List<SessionParticipant>();
}
