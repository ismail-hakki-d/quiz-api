using Microsoft.EntityFrameworkCore;
using Npgsql;
using QuizPulse.Api.Data;
using QuizPulse.Api.DTOs.Sessions;
using QuizPulse.Api.Entities;
using QuizPulse.Api.Entities.Enums;
using QuizPulse.Api.Exceptions;

namespace QuizPulse.Api.Services.Sessions;

public sealed class GameSessionService(
    AppDbContext dbContext,
    IJoinCodeGenerator joinCodeGenerator,
    ILogger<GameSessionService> logger) : IGameSessionService
{
    private const int MaxJoinCodeAttempts = 10;

    public async Task<GameSessionResponse> CreateSessionAsync(
        Guid hostId,
        CreateGameSessionRequest request,
        CancellationToken cancellationToken = default)
    {
        var host = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == hostId, cancellationToken)
            ?? throw new NotFoundException($"Host user '{hostId}' was not found.");

        var quiz = await dbContext.Quizzes
            .AsNoTracking()
            .Include(q => q.Questions)
            .FirstOrDefaultAsync(q => q.Id == request.QuizId, cancellationToken)
            ?? throw new NotFoundException($"Quiz '{request.QuizId}' was not found.");

        if (!quiz.IsPublished)
        {
            throw new BadRequestException("Only published quizzes can be used to create a game session.");
        }

        var orderedQuestions = quiz.Questions
            .OrderBy(q => q.OrderIndex)
            .ToArray();

        if (orderedQuestions.Length == 0)
        {
            throw new BadRequestException("A quiz must contain at least one question before creating a game session.");
        }

        for (var attempt = 1; attempt <= MaxJoinCodeAttempts; attempt++)
        {
            var joinCode = joinCodeGenerator.Generate();

            var exists = await dbContext.GameSessions
                .AsNoTracking()
                .AnyAsync(s => s.JoinCode == joinCode, cancellationToken);

            if (exists)
            {
                logger.LogWarning(
                    "Generated duplicate join code {JoinCode} on attempt {Attempt}/{MaxAttempts}; retrying.",
                    joinCode,
                    attempt,
                    MaxJoinCodeAttempts);
                continue;
            }

            var session = new GameSession
            {
                QuizId = quiz.Id,
                HostId = host.Id,
                JoinCode = joinCode,
                Status = SessionStatus.Waiting,
                CurrentQuestionIdx = -1,
                CreatedAt = DateTimeOffset.UtcNow
            };

            dbContext.GameSessions.Add(session);

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);

                logger.LogInformation(
                    "Created game session {SessionId} for quiz {QuizId} hosted by {HostId} with join code {JoinCode}.",
                    session.Id,
                    session.QuizId,
                    session.HostId,
                    session.JoinCode);

                return GameSessionMapper.ToResponse(
                    session,
                    quiz.Title,
                    host.Username,
                    orderedQuestions,
                    []);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex, "JoinCode"))
            {
                dbContext.Entry(session).State = EntityState.Detached;

                logger.LogWarning(
                    "Concurrent join code collision for {JoinCode} on attempt {Attempt}/{MaxAttempts}; retrying.",
                    joinCode,
                    attempt,
                    MaxJoinCodeAttempts);
            }
        }

        throw new ConflictException("Could not allocate a unique join code after multiple attempts. Please retry.");
    }

    public async Task<GameSessionResponse> GetSessionByIdAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var session = await BuildSessionReadQuery()
            .FirstOrDefaultAsync(s => s.Id == sessionId, cancellationToken)
            ?? throw new NotFoundException($"Game session '{sessionId}' was not found.");

        return MapLoadedSession(session);
    }

    public async Task<GameSessionResponse> GetSessionByJoinCodeAsync(
        string joinCode,
        CancellationToken cancellationToken = default)
    {
        var normalizedCode = GameSessionMapper.NormalizeJoinCode(joinCode);

        var session = await BuildSessionReadQuery()
            .FirstOrDefaultAsync(s => s.JoinCode == normalizedCode, cancellationToken)
            ?? throw new NotFoundException($"Game session with join code '{normalizedCode}' was not found.");

        return MapLoadedSession(session);
    }

    private IQueryable<GameSession> BuildSessionReadQuery() =>
        dbContext.GameSessions
            .AsNoTracking()
            .AsSplitQuery()
            .Include(s => s.Host)
            .Include(s => s.Quiz)
                .ThenInclude(q => q.Questions)
            .Include(s => s.Participants)
                .ThenInclude(p => p.User);

    private static GameSessionResponse MapLoadedSession(GameSession session)
    {
        var orderedQuestions = session.Quiz.Questions
            .OrderBy(q => q.OrderIndex)
            .ToArray();

        return GameSessionMapper.ToResponse(
            session,
            session.Quiz.Title,
            session.Host.Username,
            orderedQuestions,
            session.Participants.ToArray());
    }

    private static bool IsUniqueViolation(DbUpdateException ex, string? constraintToken = null)
    {
        if (ex.InnerException is not PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pgEx)
        {
            return false;
        }

        return constraintToken is null ||
               (pgEx.ConstraintName?.Contains(constraintToken, StringComparison.OrdinalIgnoreCase) ?? false);
    }
}
