using Microsoft.EntityFrameworkCore;
using Npgsql;
using QuizPulse.Api.Data;
using QuizPulse.Api.DTOs.Common;
using QuizPulse.Api.DTOs.Quizzes;
using QuizPulse.Api.Entities;
using QuizPulse.Api.Entities.Enums;
using QuizPulse.Api.Exceptions;

namespace QuizPulse.Api.Services.Quizzes;

public sealed class QuizService(
    AppDbContext dbContext,
    IQuizListCache quizListCache,
    TimeProvider timeProvider,
    ILogger<QuizService> logger) : IQuizService
{
    private const int DefaultPage = 1;
    private const int DefaultPageSize = 10;
    private const int MaxPageSize = 50;

    private static readonly Dictionary<string, QuizDifficulty> DifficultyMap =
        Enum.GetValues<QuizDifficulty>()
            .ToDictionary(d => d.ToString(), d => d, StringComparer.OrdinalIgnoreCase);

    public async Task<PagedResult<QuizSummaryResponse>> GetQuizzesAsync(
        QuizQueryParameters query,
        Guid? currentUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var page = query.Page < 1 ? DefaultPage : query.Page;
        var pageSize = query.PageSize switch
        {
            < 1 => DefaultPageSize,
            > MaxPageSize => MaxPageSize,
            _ => query.PageSize
        };

        var normalizedQuery = query with { Page = page, PageSize = pageSize };
        var isPublicListRequest =
            normalizedQuery.IsPublished == true ||
            (!isAdmin && !currentUserId.HasValue && normalizedQuery.IsPublished is null);

        if (isPublicListRequest)
        {
            return await quizListCache.GetOrCreateAsync(
                normalizedQuery,
                ct => QueryQuizzesAsync(normalizedQuery, currentUserId: null, isAdmin: false, forcePublishedOnly: true, ct),
                cancellationToken);
        }

        return await QueryQuizzesAsync(normalizedQuery, currentUserId, isAdmin, forcePublishedOnly: false, cancellationToken);
    }

    private async Task<PagedResult<QuizSummaryResponse>> QueryQuizzesAsync(
        QuizQueryParameters query,
        Guid? currentUserId,
        bool isAdmin,
        bool forcePublishedOnly,
        CancellationToken cancellationToken)
    {
        var quizzes = dbContext.Quizzes.AsNoTracking();

        if (forcePublishedOnly)
        {
            quizzes = quizzes.Where(q => q.IsPublished);
        }
        else if (!isAdmin)
        {
            // Restrict draft visibility to the quiz creator or an Admin.
            quizzes = currentUserId.HasValue
                ? quizzes.Where(q => q.IsPublished || q.CreatorId == currentUserId.Value)
                : quizzes.Where(q => q.IsPublished);
        }

        if (!forcePublishedOnly && query.IsPublished.HasValue)
        {
            quizzes = quizzes.Where(q => q.IsPublished == query.IsPublished.Value);
        }

        if (query.CreatorId.HasValue)
        {
            quizzes = quizzes.Where(q => q.CreatorId == query.CreatorId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Difficulty))
        {
            var difficulty = ParseDifficulty(query.Difficulty);
            quizzes = quizzes.Where(q => q.Difficulty == difficulty);
        }

        if (query.TagId.HasValue)
        {
            var tagId = query.TagId.Value;
            quizzes = quizzes.Where(q => q.QuizTags.Any(qt => qt.TagId == tagId));
        }

        if (!string.IsNullOrWhiteSpace(query.Tag))
        {
            var normalizedTag = query.Tag.Trim().ToLowerInvariant();
            quizzes = quizzes.Where(q => q.QuizTags.Any(qt => qt.Tag.Name.ToLower() == normalizedTag));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            quizzes = quizzes.Where(q =>
                q.Title.ToLower().Contains(term) ||
                (q.Description != null && q.Description.ToLower().Contains(term)));
        }

        var totalCount = await quizzes.CountAsync(cancellationToken);

        var sorted = ApplySorting(quizzes, query.SortBy, query.SortDirection);

        var items = await sorted
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(q => new QuizSummaryResponse(
                q.Id,
                q.CreatorId,
                q.Creator.Username,
                q.Title,
                q.Description,
                q.Difficulty.ToString(),
                q.IsPublished,
                q.Questions.Count,
                q.QuizTags
                    .OrderBy(qt => qt.Tag.Name)
                    .Select(qt => new QuizTagDto(qt.TagId, qt.Tag.Name))
                    .ToList(),
                q.CreatedAt,
                q.UpdatedAt))
            .ToListAsync(cancellationToken);

        return PagedResult<QuizSummaryResponse>.Create(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<QuizResponse> GetQuizByIdAsync(
        Guid id,
        Guid? currentUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var quiz = await dbContext.Quizzes
            .AsNoTracking()
            .Where(q => q.Id == id)
            .Select(q => new QuizResponse(
                q.Id,
                q.CreatorId,
                q.Creator.Username,
                q.Title,
                q.Description,
                q.Difficulty.ToString(),
                q.IsPublished,
                q.Questions.Count,
                q.QuizTags
                    .OrderBy(qt => qt.Tag.Name)
                    .Select(qt => new QuizTagDto(qt.TagId, qt.Tag.Name))
                    .ToList(),
                q.CreatedAt,
                q.UpdatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        if (quiz is null)
        {
            throw new NotFoundException($"Quiz with ID '{id}' was not found.");
        }

        if (!quiz.IsPublished && !isAdmin && quiz.CreatorId != currentUserId)
        {
            if (!currentUserId.HasValue)
            {
                // Avoid leaking existence of private draft quizzes to anonymous callers.
                throw new NotFoundException($"Quiz with ID '{id}' was not found.");
            }

            throw new ForbiddenException("You do not have permission to view this draft quiz.");
        }

        return quiz;
    }

    public async Task<QuizResponse> CreateQuizAsync(
        Guid creatorId,
        CreateQuizRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var creatorUsername = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == creatorId)
            .Select(u => u.Username)
            .FirstOrDefaultAsync(cancellationToken);

        if (creatorUsername is null)
        {
            throw new NotFoundException("Creator account was not found.");
        }

        var difficulty = ParseDifficulty(request.Difficulty);
        var resolvedTags = await ResolveTagsAsync(request.TagIds, cancellationToken);

        var quiz = new Quiz
        {
            CreatorId = creatorId,
            Title = request.Title.Trim(),
            Description = NormalizeDescription(request.Description),
            Difficulty = difficulty,
            IsPublished = false,
            CreatedAt = timeProvider.GetUtcNow()
        };

        foreach (var tag in resolvedTags)
        {
            quiz.QuizTags.Add(new QuizTag
            {
                Quiz = quiz,
                TagId = tag.Id
            });
        }

        dbContext.Quizzes.Add(quiz);
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Created draft quiz {QuizId} by creator {CreatorId} with {TagCount} tag(s)",
            quiz.Id,
            creatorId,
            resolvedTags.Count);

        return new QuizResponse(
            quiz.Id,
            quiz.CreatorId,
            creatorUsername,
            quiz.Title,
            quiz.Description,
            quiz.Difficulty.ToString(),
            quiz.IsPublished,
            QuestionCount: 0,
            resolvedTags.Select(t => new QuizTagDto(t.Id, t.Name)).ToList(),
            quiz.CreatedAt,
            quiz.UpdatedAt);
    }

    public async Task<QuizResponse> UpdateQuizAsync(
        Guid id,
        Guid actorId,
        bool isAdmin,
        UpdateQuizRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var quiz = await dbContext.Quizzes
            .Include(q => q.Creator)
            .Include(q => q.QuizTags)
            .FirstOrDefaultAsync(q => q.Id == id, cancellationToken);

        if (quiz is null)
        {
            throw new NotFoundException($"Quiz with ID '{id}' was not found.");
        }

        EnsureOwnership(quiz.CreatorId, actorId, isAdmin, "modify");

        var difficulty = ParseDifficulty(request.Difficulty);
        var resolvedTags = await ResolveTagsAsync(request.TagIds, cancellationToken);

        quiz.Title = request.Title.Trim();
        quiz.Description = NormalizeDescription(request.Description);
        quiz.Difficulty = difficulty;
        quiz.UpdatedAt = timeProvider.GetUtcNow();

        SyncQuizTags(quiz, resolvedTags);

        await dbContext.SaveChangesAsync(cancellationToken);

        if (quiz.IsPublished)
        {
            quizListCache.Invalidate();
        }

        var questionCount = await dbContext.Questions
            .AsNoTracking()
            .CountAsync(q => q.QuizId == quiz.Id, cancellationToken);

        logger.LogInformation(
            "Updated quiz {QuizId} by actor {ActorId} with {TagCount} tag(s)",
            quiz.Id,
            actorId,
            resolvedTags.Count);

        return new QuizResponse(
            quiz.Id,
            quiz.CreatorId,
            quiz.Creator.Username,
            quiz.Title,
            quiz.Description,
            quiz.Difficulty.ToString(),
            quiz.IsPublished,
            questionCount,
            resolvedTags.Select(t => new QuizTagDto(t.Id, t.Name)).ToList(),
            quiz.CreatedAt,
            quiz.UpdatedAt);
    }

    public async Task<QuizResponse> SetPublishStatusAsync(
        Guid id,
        Guid actorId,
        bool isAdmin,
        PublishQuizRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var quiz = await dbContext.Quizzes
            .Include(q => q.Creator)
            .Include(q => q.QuizTags)
                .ThenInclude(qt => qt.Tag)
            .FirstOrDefaultAsync(q => q.Id == id, cancellationToken);

        if (quiz is null)
        {
            throw new NotFoundException($"Quiz with ID '{id}' was not found.");
        }

        var action = request.IsPublished ? "publish" : "unpublish";
        EnsureOwnership(quiz.CreatorId, actorId, isAdmin, action);

        var questionCount = await dbContext.Questions
            .AsNoTracking()
            .CountAsync(q => q.QuizId == quiz.Id, cancellationToken);

        if (request.IsPublished && questionCount == 0)
        {
            throw new BadRequestException(
                "A quiz must contain at least one question before it can be published.");
        }

        if (quiz.IsPublished != request.IsPublished)
        {
            quiz.IsPublished = request.IsPublished;
            quiz.UpdatedAt = timeProvider.GetUtcNow();

            await dbContext.SaveChangesAsync(cancellationToken);
            quizListCache.Invalidate();

            logger.LogInformation(
                "Changed publish status of quiz {QuizId} to {IsPublished} by actor {ActorId}",
                quiz.Id,
                quiz.IsPublished,
                actorId);
        }

        return new QuizResponse(
            quiz.Id,
            quiz.CreatorId,
            quiz.Creator.Username,
            quiz.Title,
            quiz.Description,
            quiz.Difficulty.ToString(),
            quiz.IsPublished,
            questionCount,
            quiz.QuizTags
                .OrderBy(qt => qt.Tag.Name)
                .Select(qt => new QuizTagDto(qt.TagId, qt.Tag.Name))
                .ToList(),
            quiz.CreatedAt,
            quiz.UpdatedAt);
    }

    public async Task DeleteQuizAsync(
        Guid id,
        Guid actorId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var quiz = await dbContext.Quizzes
            .FirstOrDefaultAsync(q => q.Id == id, cancellationToken);

        if (quiz is null)
        {
            throw new NotFoundException($"Quiz with ID '{id}' was not found.");
        }

        EnsureOwnership(quiz.CreatorId, actorId, isAdmin, "delete");

        var hasSessions = await dbContext.GameSessions
            .AsNoTracking()
            .AnyAsync(s => s.QuizId == id, cancellationToken);

        if (hasSessions)
        {
            throw new ConflictException(
                "Cannot delete a quiz that has existing game sessions. Unpublish it instead.");
        }

        dbContext.Quizzes.Remove(quiz);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            throw new ConflictException(
                "Cannot delete a quiz that has existing game sessions. Unpublish it instead.");
        }

        if (quiz.IsPublished)
        {
            quizListCache.Invalidate();
        }

        logger.LogInformation("Deleted quiz {QuizId} by actor {ActorId}", quiz.Id, actorId);
    }

    private async Task<List<Tag>> ResolveTagsAsync(
        IReadOnlyList<int>? requestedTagIds,
        CancellationToken cancellationToken)
    {
        if (requestedTagIds is null || requestedTagIds.Count == 0)
        {
            return [];
        }

        var distinctIds = requestedTagIds.Distinct().ToList();
        var tags = await dbContext.Tags
            .AsNoTracking()
            .Where(t => distinctIds.Contains(t.Id))
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);

        if (tags.Count != distinctIds.Count)
        {
            var foundIds = tags.Select(t => t.Id).ToHashSet();
            var missingIds = distinctIds.Where(id => !foundIds.Contains(id)).Order().ToList();
            throw new BadRequestException(
                $"One or more tag IDs do not exist: {string.Join(", ", missingIds)}.");
        }

        return tags;
    }

    private static void SyncQuizTags(Quiz quiz, List<Tag> targetTags)
    {
        var targetTagIds = targetTags.Select(t => t.Id).ToHashSet();

        var toRemove = quiz.QuizTags
            .Where(qt => !targetTagIds.Contains(qt.TagId))
            .ToList();

        foreach (var existing in toRemove)
        {
            quiz.QuizTags.Remove(existing);
        }

        var currentTagIds = quiz.QuizTags.Select(qt => qt.TagId).ToHashSet();
        foreach (var tag in targetTags)
        {
            if (!currentTagIds.Contains(tag.Id))
            {
                quiz.QuizTags.Add(new QuizTag
                {
                    QuizId = quiz.Id,
                    TagId = tag.Id
                });
            }
        }
    }

    private static IOrderedQueryable<Quiz> ApplySorting(
        IQueryable<Quiz> query,
        string? sortBy,
        string? sortDirection)
    {
        var ascending = string.Equals(sortDirection?.Trim(), "asc", StringComparison.OrdinalIgnoreCase);
        var normalizedSort = sortBy?.Trim().ToLowerInvariant() ?? "createdat";

        return normalizedSort switch
        {
            "title" => ascending
                ? query.OrderBy(q => q.Title).ThenByDescending(q => q.CreatedAt)
                : query.OrderByDescending(q => q.Title).ThenByDescending(q => q.CreatedAt),

            // Difficulty is stored as text in PostgreSQL, so map explicitly to preserve Easy < Medium < Hard order.
            "difficulty" => ascending
                ? query.OrderBy(q => q.Difficulty == QuizDifficulty.Easy ? 0 : q.Difficulty == QuizDifficulty.Medium ? 1 : 2)
                       .ThenBy(q => q.Title)
                : query.OrderByDescending(q => q.Difficulty == QuizDifficulty.Easy ? 0 : q.Difficulty == QuizDifficulty.Medium ? 1 : 2)
                       .ThenBy(q => q.Title),

            "questioncount" => ascending
                ? query.OrderBy(q => q.Questions.Count).ThenByDescending(q => q.CreatedAt)
                : query.OrderByDescending(q => q.Questions.Count).ThenByDescending(q => q.CreatedAt),

            _ => ascending
                ? query.OrderBy(q => q.CreatedAt).ThenBy(q => q.Title)
                : query.OrderByDescending(q => q.CreatedAt).ThenBy(q => q.Title)
        };
    }

    private static QuizDifficulty ParseDifficulty(string rawDifficulty)
    {
        var trimmed = rawDifficulty.Trim();
        if (DifficultyMap.TryGetValue(trimmed, out var difficulty))
        {
            return difficulty;
        }

        throw new BadRequestException(
            $"Difficulty must be one of: {string.Join(", ", Enum.GetNames<QuizDifficulty>())}.");
    }

    private static string? NormalizeDescription(string? description)
    {
        return string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    private static void EnsureOwnership(Guid ownerId, Guid actorId, bool isAdmin, string action)
    {
        if (!isAdmin && ownerId != actorId)
        {
            throw new ForbiddenException($"You do not have permission to {action} this quiz.");
        }
    }
}
