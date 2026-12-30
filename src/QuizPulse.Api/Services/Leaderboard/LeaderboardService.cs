using Microsoft.EntityFrameworkCore;
using QuizPulse.Api.Data;
using QuizPulse.Api.DTOs.Leaderboard;
using QuizPulse.Api.Entities.Enums;
using QuizPulse.Api.Exceptions;

namespace QuizPulse.Api.Services.Leaderboard;

public sealed class LeaderboardService(
    AppDbContext dbContext,
    ILeaderboardCache leaderboardCache,
    TimeProvider timeProvider,
    ILogger<LeaderboardService> logger) : ILeaderboardService
{
    public const int DefaultTopLimit = 20;
    public const int MaxTopLimit = 100;

    public Task<GlobalLeaderboardResponse> GetGlobalLeaderboardAsync(
        int top = DefaultTopLimit,
        CancellationToken cancellationToken = default)
    {
        var limit = Math.Clamp(top, 1, MaxTopLimit);

        return leaderboardCache.GetOrCreateGlobalAsync(
            limit,
            token => ComputeGlobalLeaderboardAsync(limit, token),
            cancellationToken);
    }

    private async Task<GlobalLeaderboardResponse> ComputeGlobalLeaderboardAsync(
        int limit,
        CancellationToken cancellationToken)
    {

        var groupedUsers = await dbContext.SessionParticipants
            .AsNoTracking()
            .GroupBy(p => new { p.UserId, p.User.Username })
            .Select(g => new
            {
                g.Key.UserId,
                g.Key.Username,
                TotalScore = g.Sum(x => x.TotalScore),
                SessionsPlayed = g.Count(),
                CorrectAnswers = g.Sum(x => x.CorrectCount)
            })
            .OrderByDescending(x => x.TotalScore)
            .ThenByDescending(x => x.CorrectAnswers)
            .ThenBy(x => x.SessionsPlayed)
            .ThenBy(x => x.Username)
            .Take(limit)
            .ToArrayAsync(cancellationToken);

        var userIds = groupedUsers.Select(u => u.UserId).ToArray();
        var answerStatsByUser = userIds.Length == 0
            ? new Dictionary<Guid, AnswerAggregate>()
            : await dbContext.PlayerAnswers
                .AsNoTracking()
                .Where(a => userIds.Contains(a.Participant.UserId))
                .GroupBy(a => a.Participant.UserId)
                .Select(g => new AnswerAggregate(
                    g.Key,
                    g.Count(),
                    g.Average(a => (double)a.ResponseTimeMs)))
                .ToDictionaryAsync(x => x.UserId, cancellationToken);

        var entries = groupedUsers
            .Select((user, index) =>
            {
                answerStatsByUser.TryGetValue(user.UserId, out var answerStats);
                var totalAnswers = answerStats?.TotalAnswers ?? 0;
                var avgResponseMs = RoundTwoDecimals(answerStats?.AverageResponseTimeMs ?? 0.0);

                return new LeaderboardEntryResponse(
                    Rank: index + 1,
                    UserId: user.UserId,
                    Username: user.Username,
                    TotalScore: user.TotalScore,
                    SessionsPlayed: user.SessionsPlayed,
                    CorrectAnswers: user.CorrectAnswers,
                    TotalAnswers: totalAnswers,
                    AccuracyPercent: CalculateAccuracyPercent(user.CorrectAnswers, totalAnswers),
                    AverageResponseTimeMs: avgResponseMs);
            })
            .ToArray();

        logger.LogInformation(
            "Computed global leaderboard with {EntryCount} entries (limit {Limit}).",
            entries.Length,
            limit);

        return new GlobalLeaderboardResponse(
            Limit: limit,
            GeneratedAt: timeProvider.GetUtcNow(),
            FromCache: false,
            Entries: entries);
    }

    public async Task<SessionScoreboardResponse> GetSessionScoreboardAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var sessionMeta = await dbContext.GameSessions
            .AsNoTracking()
            .Where(s => s.Id == sessionId)
            .Select(s => new
            {
                s.Id,
                s.QuizId,
                QuizTitle = s.Quiz.Title,
                s.JoinCode,
                s.Status,
                TotalQuestions = s.Quiz.Questions.Count,
                s.StartedAt,
                s.EndedAt
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Game session '{sessionId}' was not found.");

        var rawParticipants = await dbContext.SessionParticipants
            .AsNoTracking()
            .Where(p => p.SessionId == sessionId)
            .Select(p => new
            {
                p.Id,
                p.UserId,
                Username = p.User.Username,
                p.TotalScore,
                p.CorrectCount,
                AnsweredCount = p.Answers.Count,
                AverageResponseTimeMs = p.Answers.Average(a => (double?)a.ResponseTimeMs) ?? 0.0,
                p.JoinedAt
            })
            .ToArrayAsync(cancellationToken);

        var orderedParticipants = rawParticipants
            .OrderByDescending(p => p.TotalScore)
            .ThenByDescending(p => p.CorrectCount)
            .ThenBy(p => p.AverageResponseTimeMs)
            .ThenBy(p => p.JoinedAt)
            .Select((p, index) => new SessionScoreboardEntryResponse(
                Rank: index + 1,
                ParticipantId: p.Id,
                UserId: p.UserId,
                Username: p.Username,
                TotalScore: p.TotalScore,
                CorrectCount: p.CorrectCount,
                AnsweredCount: p.AnsweredCount,
                AccuracyPercent: CalculateAccuracyPercent(p.CorrectCount, p.AnsweredCount),
                AverageResponseTimeMs: RoundTwoDecimals(p.AverageResponseTimeMs),
                JoinedAt: p.JoinedAt))
            .ToArray();

        return new SessionScoreboardResponse(
            SessionId: sessionMeta.Id,
            QuizId: sessionMeta.QuizId,
            QuizTitle: sessionMeta.QuizTitle,
            JoinCode: sessionMeta.JoinCode,
            Status: sessionMeta.Status,
            TotalQuestions: sessionMeta.TotalQuestions,
            StartedAt: sessionMeta.StartedAt,
            EndedAt: sessionMeta.EndedAt,
            GeneratedAt: timeProvider.GetUtcNow(),
            Entries: orderedParticipants);
    }

    public async Task<PlayerStatsResponse> GetPlayerStatsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.Id, u.Username })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"User '{userId}' was not found.");

        var participationSummary = await dbContext.SessionParticipants
            .AsNoTracking()
            .Where(p => p.UserId == userId)
            .GroupBy(p => p.UserId)
            .Select(g => new
            {
                TotalScore = g.Sum(x => x.TotalScore),
                SessionsPlayed = g.Count(),
                FinishedSessionsPlayed = g.Count(x => x.Session.Status == SessionStatus.Finished),
                CorrectAnswers = g.Sum(x => x.CorrectCount),
                BestSessionScore = g.Max(x => x.TotalScore)
            })
            .FirstOrDefaultAsync(cancellationToken);

        var answerSummary = await dbContext.PlayerAnswers
            .AsNoTracking()
            .Where(a => a.Participant.UserId == userId)
            .GroupBy(a => a.Participant.UserId)
            .Select(g => new
            {
                TotalAnswers = g.Count(),
                AverageResponseTimeMs = g.Average(a => (double)a.ResponseTimeMs)
            })
            .FirstOrDefaultAsync(cancellationToken);

        var wins = await dbContext.SessionParticipants
            .AsNoTracking()
            .CountAsync(
                p => p.UserId == userId &&
                     p.Session.Status == SessionStatus.Finished &&
                     p.TotalScore > 0 &&
                     !dbContext.SessionParticipants.Any(
                         other => other.SessionId == p.SessionId && other.TotalScore > p.TotalScore),
                cancellationToken);

        var hostedSessionsCount = await dbContext.GameSessions
            .AsNoTracking()
            .CountAsync(s => s.HostId == userId, cancellationToken);

        var totalScore = participationSummary?.TotalScore ?? 0;
        var sessionsPlayed = participationSummary?.SessionsPlayed ?? 0;
        var correctAnswers = participationSummary?.CorrectAnswers ?? 0;
        var totalAnswers = answerSummary?.TotalAnswers ?? 0;

        int? globalRank = null;
        if (sessionsPlayed > 0)
        {
            var higherRankedUsers = await dbContext.SessionParticipants
                .AsNoTracking()
                .GroupBy(p => p.UserId)
                .Select(g => g.Sum(x => x.TotalScore))
                .CountAsync(score => score > totalScore, cancellationToken);

            globalRank = higherRankedUsers + 1;
        }

        return new PlayerStatsResponse(
            UserId: user.Id,
            Username: user.Username,
            GlobalRank: globalRank,
            TotalScore: totalScore,
            SessionsPlayed: sessionsPlayed,
            FinishedSessionsPlayed: participationSummary?.FinishedSessionsPlayed ?? 0,
            Wins: wins,
            CorrectAnswers: correctAnswers,
            TotalAnswers: totalAnswers,
            AccuracyPercent: CalculateAccuracyPercent(correctAnswers, totalAnswers),
            AverageResponseTimeMs: RoundTwoDecimals(answerSummary?.AverageResponseTimeMs ?? 0.0),
            BestSessionScore: participationSummary?.BestSessionScore ?? 0,
            HostedSessionsCount: hostedSessionsCount);
    }

    private static double CalculateAccuracyPercent(int correctCount, int totalAnswers)
    {
        if (totalAnswers <= 0 || correctCount <= 0)
        {
            return 0.0;
        }

        var ratio = Math.Clamp((double)correctCount / totalAnswers, 0.0, 1.0);
        return Math.Round(ratio * 100.0, 2, MidpointRounding.AwayFromZero);
    }

    private static double RoundTwoDecimals(double value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private sealed record AnswerAggregate(Guid UserId, int TotalAnswers, double AverageResponseTimeMs);
}
