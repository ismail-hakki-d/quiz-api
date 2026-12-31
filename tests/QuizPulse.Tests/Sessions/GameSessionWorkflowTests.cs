using Microsoft.Extensions.Logging.Abstractions;
using QuizPulse.Api.Data;
using QuizPulse.Api.DTOs.Leaderboard;
using QuizPulse.Api.DTOs.Sessions;
using QuizPulse.Api.Entities;
using QuizPulse.Api.Entities.Enums;
using QuizPulse.Api.Exceptions;
using QuizPulse.Api.Services.Leaderboard;
using QuizPulse.Api.Services.Realtime;
using QuizPulse.Api.Services.Sessions;
using QuizPulse.Tests.Helpers;

namespace QuizPulse.Tests.Sessions;

public sealed class GameSessionWorkflowTests
{
    private const string AmbiguousChars = "0O1IL";

    [Fact]
    public void JoinCodeGenerator_GeneratesUnambiguousAlphanumericCodes()
    {
        var generator = new JoinCodeGenerator();

        for (var i = 0; i < 50; i++)
        {
            var code = generator.Generate();
            Assert.Equal(JoinCodeGenerator.DefaultLength, code.Length);
            Assert.All(code, ch => Assert.True(char.IsAsciiLetterUpper(ch) || char.IsAsciiDigit(ch)));
            Assert.DoesNotContain(code, ch => AmbiguousChars.Contains(ch));
        }
    }

    [Fact]
    public async Task JoinSessionAsync_WhenAlreadyJoined_ThrowsConflict()
    {
        await using var dbContext = TestDbContextFactory.Create();
        var (host, player, _, session) = await SeedWaitingSessionAsync(dbContext);
        var service = CreateService(dbContext, out _, out _);

        await service.JoinSessionAsync(player.Id, new JoinSessionRequest(session.JoinCode.ToLowerInvariant()));

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.JoinSessionAsync(player.Id, new JoinSessionRequest(session.JoinCode)));

        Assert.NotEqual(host.Id, player.Id);
    }

    [Fact]
    public async Task JoinSessionAsync_WhenSessionAlreadyActive_ThrowsConflict()
    {
        await using var dbContext = TestDbContextFactory.Create();
        var (_, player, _, session) = await SeedWaitingSessionAsync(dbContext, status: SessionStatus.Active);
        var service = CreateService(dbContext, out _, out _);

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.JoinSessionAsync(player.Id, new JoinSessionRequest(session.JoinCode)));
    }

    [Fact]
    public async Task UpdateSessionStatusAsync_WhenExpectedRowVersionIsStale_ThrowsConflict()
    {
        await using var dbContext = TestDbContextFactory.Create();
        var (host, _, _, session) = await SeedWaitingSessionAsync(dbContext, rowVersion: 10u);
        var service = CreateService(dbContext, out _, out _);

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.UpdateSessionStatusAsync(
                session.Id,
                host.Id,
                new UpdateSessionStatusRequest(Status: SessionStatus.Active, ExpectedRowVersion: 9u)));
    }

    [Fact]
    public async Task UpdateSessionStatusAsync_WhenCallerIsNotHostOrAdmin_ThrowsForbidden()
    {
        await using var dbContext = TestDbContextFactory.Create();
        var (_, player, _, session) = await SeedWaitingSessionAsync(dbContext);
        var service = CreateService(dbContext, out _, out _);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.UpdateSessionStatusAsync(
                session.Id,
                player.Id,
                new UpdateSessionStatusRequest(Status: SessionStatus.Active)));
    }

    [Fact]
    public async Task UpdateSessionStatusAsync_WhenFinishing_InvalidatesLeaderboardCacheAndBroadcasts()
    {
        await using var dbContext = TestDbContextFactory.Create();
        var (host, _, _, session) = await SeedWaitingSessionAsync(dbContext, status: SessionStatus.Active);
        var service = CreateService(dbContext, out var cacheSpy, out var notifierSpy);

        var response = await service.UpdateSessionStatusAsync(
            session.Id,
            host.Id,
            new UpdateSessionStatusRequest(Status: SessionStatus.Finished));

        Assert.Equal(SessionStatus.Finished, response.Status);
        Assert.NotNull(response.EndedAt);
        Assert.Equal(1, cacheSpy.InvalidateCalls);
        Assert.Equal(1, notifierSpy.SessionUpdatedCalls);
        Assert.Equal(1, notifierSpy.SessionFinishedCalls);
    }

    private static GameSessionService CreateService(
        AppDbContext dbContext,
        out SpyLeaderboardCache cacheSpy,
        out SpyRealtimeNotifier notifierSpy)
    {
        cacheSpy = new SpyLeaderboardCache();
        notifierSpy = new SpyRealtimeNotifier();
        var timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 12, 31, 17, 0, 0, TimeSpan.Zero));
        var leaderboardService = new LeaderboardService(
            dbContext,
            cacheSpy,
            timeProvider,
            NullLogger<LeaderboardService>.Instance);

        return new GameSessionService(
            dbContext,
            new JoinCodeGenerator(),
            cacheSpy,
            leaderboardService,
            notifierSpy,
            NullLogger<GameSessionService>.Instance);
    }

    private static async Task<(User Host, User Player, Quiz Quiz, GameSession Session)> SeedWaitingSessionAsync(
        AppDbContext dbContext,
        SessionStatus status = SessionStatus.Waiting,
        uint rowVersion = 1u)
    {
        var host = new User
        {
            Username = "host_user",
            Email = "host@quizpulse.test",
            PasswordHash = "hash",
            Role = UserRole.Creator
        };
        var player = new User
        {
            Username = "player_one",
            Email = "player1@quizpulse.test",
            PasswordHash = "hash",
            Role = UserRole.Player
        };
        var quiz = new Quiz
        {
            CreatorId = host.Id,
            Title = "Concurrency Quiz",
            Difficulty = QuizDifficulty.Medium,
            IsPublished = true,
            Questions =
            [
                new Question
                {
                    Text = "Sample Q1",
                    OptionsJson = "[\"A\",\"B\"]",
                    CorrectOptionIndex = 0,
                    TimeLimitSeconds = 20,
                    BasePoints = 1000,
                    OrderIndex = 0
                }
            ]
        };
        var session = new GameSession
        {
            QuizId = quiz.Id,
            HostId = host.Id,
            JoinCode = "ABC234",
            Status = status,
            CurrentQuestionIdx = status == SessionStatus.Active ? 0 : -1,
            StartedAt = status == SessionStatus.Active ? DateTimeOffset.UtcNow : null,
            RowVersion = rowVersion
        };

        dbContext.Users.AddRange(host, player);
        dbContext.Quizzes.Add(quiz);
        dbContext.GameSessions.Add(session);
        await dbContext.SaveChangesAsync();

        return (host, player, quiz, session);
    }

    private sealed class SpyLeaderboardCache : ILeaderboardCache
    {
        public int InvalidateCalls { get; private set; }

        public Task<GlobalLeaderboardResponse> GetOrCreateGlobalAsync(
            int limit,
            Func<CancellationToken, Task<GlobalLeaderboardResponse>> factory,
            CancellationToken cancellationToken = default) => factory(cancellationToken);

        public void Invalidate() => InvalidateCalls++;
    }

    private sealed class SpyRealtimeNotifier : IQuizRealtimeNotifier
    {
        public int ParticipantJoinedCalls { get; private set; }
        public int SessionUpdatedCalls { get; private set; }
        public int ScoreboardUpdatedCalls { get; private set; }
        public int SessionFinishedCalls { get; private set; }

        public Task NotifyParticipantJoinedAsync(
            string joinCode,
            SessionParticipantResponse participant,
            CancellationToken cancellationToken = default)
        {
            ParticipantJoinedCalls++;
            return Task.CompletedTask;
        }

        public Task NotifySessionUpdatedAsync(
            GameSessionResponse session,
            CancellationToken cancellationToken = default)
        {
            SessionUpdatedCalls++;
            return Task.CompletedTask;
        }

        public Task NotifyScoreboardUpdatedAsync(
            string joinCode,
            SessionScoreboardResponse scoreboard,
            CancellationToken cancellationToken = default)
        {
            ScoreboardUpdatedCalls++;
            return Task.CompletedTask;
        }

        public Task NotifySessionFinishedAsync(
            string joinCode,
            SessionScoreboardResponse finalScoreboard,
            CancellationToken cancellationToken = default)
        {
            SessionFinishedCalls++;
            return Task.CompletedTask;
        }
    }
}
