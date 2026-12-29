using Microsoft.EntityFrameworkCore;
using Npgsql;
using QuizPulse.Api.Data;
using QuizPulse.Api.DTOs.Tags;
using QuizPulse.Api.Entities;
using QuizPulse.Api.Exceptions;
using QuizPulse.Api.Services.Quizzes;

namespace QuizPulse.Api.Services.Tags;

public sealed class TagService(
    AppDbContext dbContext,
    IQuizListCache quizListCache,
    ILogger<TagService> logger) : ITagService
{
    public async Task<IReadOnlyList<TagResponse>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.Tags
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => new TagResponse(t.Id, t.Name, t.QuizTags.Count))
            .ToListAsync(cancellationToken);
    }

    public async Task<TagResponse> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var tag = await dbContext.Tags
            .AsNoTracking()
            .Where(t => t.Id == id)
            .Select(t => new TagResponse(t.Id, t.Name, t.QuizTags.Count))
            .FirstOrDefaultAsync(cancellationToken);

        return tag ?? throw new NotFoundException($"Tag with ID '{id}' was not found.");
    }

    public async Task<TagResponse> CreateAsync(
        CreateTagRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var name = request.Name.Trim();
        var normalizedName = name.ToLowerInvariant();

        var exists = await dbContext.Tags
            .AsNoTracking()
            .AnyAsync(t => t.Name.ToLower() == normalizedName, cancellationToken);
        if (exists)
        {
            throw new ConflictException($"A tag named '{name}' already exists.");
        }

        var tag = new Tag
        {
            Name = name
        };

        dbContext.Tags.Add(tag);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException($"A tag named '{name}' already exists.");
        }

        logger.LogInformation("Created tag {TagId} ({TagName})", tag.Id, tag.Name);

        return new TagResponse(tag.Id, tag.Name, 0);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var tag = await dbContext.Tags
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (tag is null)
        {
            throw new NotFoundException($"Tag with ID '{id}' was not found.");
        }

        var affectsPublishedQuiz = await dbContext.QuizTags
            .AsNoTracking()
            .AnyAsync(qt => qt.TagId == id && qt.Quiz.IsPublished, cancellationToken);

        dbContext.Tags.Remove(tag);
        await dbContext.SaveChangesAsync(cancellationToken);

        if (affectsPublishedQuiz)
        {
            quizListCache.Invalidate();
        }

        logger.LogInformation("Deleted tag {TagId} ({TagName})", tag.Id, tag.Name);
    }
}
