using Microsoft.EntityFrameworkCore;
using Npgsql;
using QuizPulse.Api.Data;
using QuizPulse.Api.DTOs.Answers;
using QuizPulse.Api.Entities;
using QuizPulse.Api.Exceptions;
using QuizPulse.Api.Services.Leaderboard;
using QuizPulse.Api.Services.Realtime;
using QuizPulse.Api.Services.Sessions;

namespace QuizPulse.Api.Services.Answers;

public sealed class AnswerService(
    AppDbContext dbContext,
    ISpeedScoringCalculator scoringCalculator,
    ILeaderboardCache leaderboardCache,
    ILeaderboardService leaderboardService,
    IQuizRealtimeNotifier realtimeNotifier,
    TimeProvider timeProvider,
    ILogger<AnswerService> logger) : IAnswerService
{
    public async Task<SubmitAnswerResponse> SubmitAnswerAsync(
        Guid sessionId,
        Guid userId,
        SubmitAnswerRequest request,
        CancellationToken cancellationToken = default)
    {
        var session = await dbContext.GameSessions
            .AsNoTracking()
            .Include(s => s.Quiz)
                .ThenInclude(q => q.Questions)
            .FirstOrDefaultAsync(s => s.Id == sessionId, cancellationToken)
            ?? throw new NotFoundException($"Game session '{sessionId}' was not found.");

        AnswerSubmissionGuards.EnsureSessionActive(session.Status, sessionId);

        var orderedQuestions = session.Quiz.Questions
            .OrderBy(q => q.OrderIndex)
            .ToArray();

        if (session.CurrentQuestionIdx < 0 || session.CurrentQuestionIdx >= orderedQuestions.Length)
        {
            throw new ConflictException(
                $"Game session '{sessionId}' does not currently have an active question.");
        }

        var activeQuestion = orderedQuestions[session.CurrentQuestionIdx];
        var requestedQuestion = orderedQuestions.FirstOrDefault(q => q.Id == request.QuestionId)
            ?? throw new NotFoundException(
                $"Question '{request.QuestionId}' does not belong to session '{sessionId}'.");

        AnswerSubmissionGuards.EnsureQuestionIsCurrent(requestedQuestion.Id, activeQuestion.Id, sessionId);

        var options = GameSessionMapper.ParseOptions(activeQuestion.OptionsJson);
        AnswerSubmissionGuards.EnsureOptionInRange(request.SelectedOptionIndex, options.Count, activeQuestion.Id);
        AnswerSubmissionGuards.EnsureWithinTimeLimit(request.ResponseTimeMs, activeQuestion.TimeLimitSeconds, activeQuestion.Id);

        var participant = await dbContext.SessionParticipants
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.SessionId == sessionId && p.UserId == userId, cancellationToken)
            ?? throw new ForbiddenException("You must join this game session before submitting answers.");

        var alreadyAnswered = await dbContext.PlayerAnswers
            .AsNoTracking()
            .AnyAsync(a => a.ParticipantId == participant.Id && a.QuestionId == activeQuestion.Id, cancellationToken);

        AnswerSubmissionGuards.EnsureNotDuplicate(alreadyAnswered, participant.Id, activeQuestion.Id);

        var isCorrect = request.SelectedOptionIndex == activeQuestion.CorrectOptionIndex;
        var pointsAwarded = scoringCalculator.CalculatePoints(
            activeQuestion.BasePoints,
            activeQuestion.TimeLimitSeconds,
            request.ResponseTimeMs,
            isCorrect);

        var answer = new PlayerAnswer
        {
            ParticipantId = participant.Id,
            QuestionId = activeQuestion.Id,
            SelectedOptionIndex = request.SelectedOptionIndex,
            IsCorrect = isCorrect,
            ResponseTimeMs = request.ResponseTimeMs,
            Points = pointsAwarded,
            AnsweredAt = timeProvider.GetUtcNow()
        };

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        dbContext.PlayerAnswers.Add(answer);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            await transaction.RollbackAsync(cancellationToken);
            dbContext.Entry(answer).State = EntityState.Detached;

            logger.LogWarning(
                "Concurrent duplicate answer rejected for participant {ParticipantId} (user {UserId}) on question {QuestionId} in session {SessionId}.",
                participant.Id,
                userId,
                activeQuestion.Id,
                sessionId);

            throw new ConflictException(
                $"Participant '{participant.Id}' has already submitted an answer for question '{activeQuestion.Id}'.");
        }

        // Atomic SQL increment avoids lost-update races on participant totals.
        var updatedRows = await dbContext.SessionParticipants
            .Where(p => p.Id == participant.Id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(p => p.TotalScore, p => p.TotalScore + pointsAwarded)
                .SetProperty(p => p.CorrectCount, p => p.CorrectCount + (isCorrect ? 1 : 0)),
                cancellationToken);

        if (updatedRows == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new NotFoundException($"Participant '{participant.Id}' was not found in session '{sessionId}'.");
        }

        var updatedTotals = await dbContext.SessionParticipants
            .AsNoTracking()
            .Where(p => p.Id == participant.Id)
            .Select(p => new { p.TotalScore, p.CorrectCount })
            .FirstAsync(cancellationToken);

        var answeredCount = await dbContext.PlayerAnswers
            .AsNoTracking()
            .CountAsync(a => a.ParticipantId == participant.Id, cancellationToken);

        var accuracyPercent = scoringCalculator.CalculateAccuracyPercent(
            updatedTotals.CorrectCount,
            answeredCount);

        await transaction.CommitAsync(cancellationToken);
        leaderboardCache.Invalidate();

        var scoreboard = await leaderboardService.GetSessionScoreboardAsync(sessionId, cancellationToken);
        await realtimeNotifier.NotifyScoreboardUpdatedAsync(session.JoinCode, scoreboard, cancellationToken);

        logger.LogInformation(
            "Recorded answer {AnswerId} for participant {ParticipantId} (user {UserId}) in session {SessionId} on question {QuestionId}: IsCorrect={IsCorrect}, Points={PointsAwarded}, ResponseTimeMs={ResponseTimeMs}, TotalScore={TotalScore}, Accuracy={AccuracyPercent}%.",
            answer.Id,
            participant.Id,
            userId,
            sessionId,
            activeQuestion.Id,
            isCorrect,
            pointsAwarded,
            request.ResponseTimeMs,
            updatedTotals.TotalScore,
            accuracyPercent);

        return new SubmitAnswerResponse(
            AnswerId: answer.Id,
            SessionId: sessionId,
            ParticipantId: participant.Id,
            QuestionId: activeQuestion.Id,
            SelectedOptionIndex: answer.SelectedOptionIndex,
            IsCorrect: answer.IsCorrect,
            PointsAwarded: answer.Points,
            ResponseTimeMs: answer.ResponseTimeMs,
            TotalScore: updatedTotals.TotalScore,
            CorrectCount: updatedTotals.CorrectCount,
            AnsweredCount: answeredCount,
            AccuracyPercent: accuracyPercent,
            AnsweredAt: answer.AnsweredAt);
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
