using Microsoft.EntityFrameworkCore;
using Npgsql;
using QuizPulse.Api.Data;
using QuizPulse.Api.DTOs.Sessions;
using QuizPulse.Api.Entities;
using QuizPulse.Api.Entities.Enums;
using QuizPulse.Api.Exceptions;
using QuizPulse.Api.Services.Leaderboard;
using QuizPulse.Api.Services.Realtime;

namespace QuizPulse.Api.Services.Sessions;

public sealed class GameSessionService(
    AppDbContext dbContext,
    IJoinCodeGenerator joinCodeGenerator,
    ILeaderboardCache leaderboardCache,
    ILeaderboardService leaderboardService,
    IQuizRealtimeNotifier realtimeNotifier,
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

    public async Task<SessionParticipantResponse> JoinSessionAsync(
        Guid userId,
        JoinSessionRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedCode = GameSessionMapper.NormalizeJoinCode(request.JoinCode);

        var user = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException($"User '{userId}' was not found.");

        var session = await dbContext.GameSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.JoinCode == normalizedCode, cancellationToken)
            ?? throw new NotFoundException($"Game session with join code '{normalizedCode}' was not found.");

        if (session.Status != SessionStatus.Waiting)
        {
            logger.LogWarning(
                "Rejected join attempt by user {UserId} for session {SessionId} ({JoinCode}) because status is {Status}.",
                userId,
                session.Id,
                normalizedCode,
                session.Status);

            throw new ConflictException(
                $"Cannot join session '{normalizedCode}' because it is already {session.Status}.");
        }

        var alreadyJoined = await dbContext.SessionParticipants
            .AsNoTracking()
            .AnyAsync(p => p.SessionId == session.Id && p.UserId == userId, cancellationToken);

        if (alreadyJoined)
        {
            logger.LogWarning(
                "Rejected duplicate join attempt by user {UserId} for session {SessionId} ({JoinCode}).",
                userId,
                session.Id,
                normalizedCode);

            throw new ConflictException(
                $"User '{user.Username}' has already joined session '{normalizedCode}'.");
        }

        var participant = new SessionParticipant
        {
            SessionId = session.Id,
            UserId = user.Id,
            TotalScore = 0,
            CorrectCount = 0,
            JoinedAt = DateTimeOffset.UtcNow
        };

        dbContext.SessionParticipants.Add(participant);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex, "SessionId_UserId"))
        {
            dbContext.Entry(participant).State = EntityState.Detached;

            logger.LogWarning(
                "Concurrent duplicate join rejected for user {UserId} on session {SessionId} ({JoinCode}).",
                userId,
                session.Id,
                normalizedCode);

            throw new ConflictException(
                $"User '{user.Username}' has already joined session '{normalizedCode}'.");
        }

        logger.LogInformation(
            "User {UserId} joined session {SessionId} ({JoinCode}) as participant {ParticipantId}.",
            user.Id,
            session.Id,
            normalizedCode,
            participant.Id);

        // Build response directly from already-loaded user fields instead of attaching a detached User entity.
        var participantResponse = new SessionParticipantResponse(
            Id: participant.Id,
            UserId: user.Id,
            Username: user.Username,
            TotalScore: participant.TotalScore,
            CorrectCount: participant.CorrectCount,
            JoinedAt: participant.JoinedAt);

        await realtimeNotifier.NotifyParticipantJoinedAsync(
            normalizedCode,
            participantResponse,
            cancellationToken);

        return participantResponse;
    }

    public async Task<IReadOnlyList<SessionParticipantResponse>> GetParticipantsAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var sessionExists = await dbContext.GameSessions
            .AsNoTracking()
            .AnyAsync(s => s.Id == sessionId, cancellationToken);

        if (!sessionExists)
        {
            throw new NotFoundException($"Game session '{sessionId}' was not found.");
        }

        var participants = await dbContext.SessionParticipants
            .AsNoTracking()
            .Include(p => p.User)
            .Where(p => p.SessionId == sessionId)
            .OrderByDescending(p => p.TotalScore)
            .ThenBy(p => p.JoinedAt)
            .ToArrayAsync(cancellationToken);

        return participants
            .Select(GameSessionMapper.ToParticipantResponse)
            .ToArray();
    }

    public async Task<GameSessionResponse> UpdateSessionStatusAsync(
        Guid sessionId,
        Guid actorId,
        UpdateSessionStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var actor = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == actorId, cancellationToken)
            ?? throw new NotFoundException($"User '{actorId}' was not found.");

        var session = await dbContext.GameSessions
            .AsSplitQuery()
            .Include(s => s.Host)
            .Include(s => s.Quiz)
                .ThenInclude(q => q.Questions)
            .Include(s => s.Participants)
                .ThenInclude(p => p.User)
            .FirstOrDefaultAsync(s => s.Id == sessionId, cancellationToken)
            ?? throw new NotFoundException($"Game session '{sessionId}' was not found.");

        if (session.HostId != actor.Id && actor.Role != UserRole.Admin)
        {
            logger.LogWarning(
                "Rejected status update for session {SessionId} by unauthorized user {ActorId}.",
                sessionId,
                actorId);

            throw new ForbiddenException("Only the session host or an Admin can update session status.");
        }

        if (request.ExpectedRowVersion.HasValue && request.ExpectedRowVersion.Value != session.RowVersion)
        {
            logger.LogWarning(
                "Optimistic concurrency mismatch for session {SessionId} by user {ActorId}: expected {ExpectedRowVersion}, actual {ActualRowVersion}.",
                sessionId,
                actorId,
                request.ExpectedRowVersion.Value,
                session.RowVersion);

            throw new ConflictException(
                $"Session '{sessionId}' was modified by another request (expected row version {request.ExpectedRowVersion.Value}, current {session.RowVersion}). Refresh and retry.");
        }

        var orderedQuestions = session.Quiz.Questions
            .OrderBy(q => q.OrderIndex)
            .ToArray();

        var previousStatus = session.Status;
        var previousQuestionIdx = session.CurrentQuestionIdx;

        var transition = SessionStateMachine.ApplyTransition(
            currentStatus: session.Status,
            currentQuestionIdx: session.CurrentQuestionIdx,
            totalQuestions: orderedQuestions.Length,
            currentStartedAt: session.StartedAt,
            currentEndedAt: session.EndedAt,
            targetStatus: request.Status,
            advanceToNextQuestion: request.AdvanceToNextQuestion,
            utcNow: DateTimeOffset.UtcNow);

        // Pin the PostgreSQL xmin concurrency token so SaveChangesAsync rejects concurrent updates at the database layer.
        if (request.ExpectedRowVersion.HasValue)
        {
            dbContext.Entry(session).Property(s => s.RowVersion).OriginalValue = request.ExpectedRowVersion.Value;
        }

        session.Status = transition.Status;
        session.CurrentQuestionIdx = transition.CurrentQuestionIdx;
        session.StartedAt = transition.StartedAt;
        session.EndedAt = transition.EndedAt;

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            dbContext.Entry(session).State = EntityState.Detached;

            logger.LogWarning(
                ex,
                "Concurrent update conflict on session {SessionId} by user {ActorId} (expected row version {ExpectedRowVersion}).",
                sessionId,
                actorId,
                request.ExpectedRowVersion);

            throw new ConflictException(
                $"Session '{sessionId}' was updated concurrently by another request. Refresh the session state and retry.");
        }

        if (session.Status == SessionStatus.Finished)
        {
            leaderboardCache.Invalidate();
        }

        logger.LogInformation(
            "Updated session {SessionId} state from {PreviousStatus} (Q{PreviousIdx}) to {NewStatus} (Q{NewIdx}) by {ActorId}.",
            session.Id,
            previousStatus,
            previousQuestionIdx,
            session.Status,
            session.CurrentQuestionIdx,
            actor.Id);

        var response = GameSessionMapper.ToResponse(
            session,
            session.Quiz.Title,
            session.Host.Username,
            orderedQuestions,
            session.Participants.ToArray());

        await realtimeNotifier.NotifySessionUpdatedAsync(response, cancellationToken);

        if (session.Status == SessionStatus.Finished)
        {
            var finalScoreboard = await leaderboardService.GetSessionScoreboardAsync(session.Id, cancellationToken);
            await realtimeNotifier.NotifySessionFinishedAsync(session.JoinCode, finalScoreboard, cancellationToken);
        }

        return response;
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
