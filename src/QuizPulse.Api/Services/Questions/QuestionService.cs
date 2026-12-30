using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using QuizPulse.Api.Data;
using QuizPulse.Api.DTOs.Questions;
using QuizPulse.Api.Entities;
using QuizPulse.Api.Exceptions;
using QuizPulse.Api.Services.Quizzes;

namespace QuizPulse.Api.Services.Questions;

public sealed class QuestionService(
    AppDbContext dbContext,
    IQuizListCache quizListCache,
    TimeProvider timeProvider,
    ILogger<QuestionService> logger) : IQuestionService
{
    public async Task<IReadOnlyList<QuestionResponse>> GetQuestionsAsync(
        Guid quizId,
        Guid? currentUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var quiz = await dbContext.Quizzes
            .AsNoTracking()
            .Where(q => q.Id == quizId)
            .Select(q => new { q.Id, q.CreatorId, q.IsPublished })
            .FirstOrDefaultAsync(cancellationToken);

        if (quiz is null)
        {
            throw new NotFoundException($"Quiz with ID '{quizId}' was not found.");
        }

        EnsureCanViewQuizQuestions(quiz.CreatorId, quiz.IsPublished, quizId, currentUserId, isAdmin);

        var includeAnswer = isAdmin || (currentUserId.HasValue && quiz.CreatorId == currentUserId.Value);

        var questions = await dbContext.Questions
            .AsNoTracking()
            .Where(q => q.QuizId == quizId)
            .OrderBy(q => q.OrderIndex)
            .ThenBy(q => q.Id)
            .ToListAsync(cancellationToken);

        return questions
            .Select(q => MapToResponse(q, includeAnswer))
            .ToList();
    }

    public async Task<QuestionResponse> GetQuestionByIdAsync(
        Guid quizId,
        Guid questionId,
        Guid? currentUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var quiz = await dbContext.Quizzes
            .AsNoTracking()
            .Where(q => q.Id == quizId)
            .Select(q => new { q.Id, q.CreatorId, q.IsPublished })
            .FirstOrDefaultAsync(cancellationToken);

        if (quiz is null)
        {
            throw new NotFoundException($"Quiz with ID '{quizId}' was not found.");
        }

        EnsureCanViewQuizQuestions(quiz.CreatorId, quiz.IsPublished, quizId, currentUserId, isAdmin);

        var question = await dbContext.Questions
            .AsNoTracking()
            .FirstOrDefaultAsync(q => q.Id == questionId && q.QuizId == quizId, cancellationToken);

        if (question is null)
        {
            throw new NotFoundException($"Question with ID '{questionId}' was not found in quiz '{quizId}'.");
        }

        var includeAnswer = isAdmin || (currentUserId.HasValue && quiz.CreatorId == currentUserId.Value);
        return MapToResponse(question, includeAnswer);
    }

    public async Task<QuestionResponse> CreateQuestionAsync(
        Guid quizId,
        Guid actorId,
        bool isAdmin,
        CreateQuestionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var quiz = await dbContext.Quizzes
            .FirstOrDefaultAsync(q => q.Id == quizId, cancellationToken);

        if (quiz is null)
        {
            throw new NotFoundException($"Quiz with ID '{quizId}' was not found.");
        }

        EnsureOwnership(quiz.CreatorId, actorId, isAdmin, "add questions to");

        var existingQuestions = await dbContext.Questions
            .Where(q => q.QuizId == quizId)
            .OrderBy(q => q.OrderIndex)
            .ThenBy(q => q.Id)
            .ToListAsync(cancellationToken);

        var normalizedOptions = NormalizeOptions(request.Options);
        var question = new Question
        {
            QuizId = quizId,
            Text = request.Text.Trim(),
            OptionsJson = JsonSerializer.Serialize(normalizedOptions),
            CorrectOptionIndex = request.CorrectOptionIndex,
            TimeLimitSeconds = request.TimeLimitSeconds,
            BasePoints = request.BasePoints
        };

        var insertIndex = request.OrderIndex.HasValue
            ? Math.Clamp(request.OrderIndex.Value, 0, existingQuestions.Count)
            : existingQuestions.Count;

        existingQuestions.Insert(insertIndex, question);
        NormalizeOrderIndexes(existingQuestions);

        dbContext.Questions.Add(question);
        quiz.UpdatedAt = timeProvider.GetUtcNow();

        await dbContext.SaveChangesAsync(cancellationToken);

        if (quiz.IsPublished)
        {
            quizListCache.Invalidate();
        }

        logger.LogInformation(
            "Added question {QuestionId} to quiz {QuizId} at order index {OrderIndex} by actor {ActorId}",
            question.Id,
            quizId,
            question.OrderIndex,
            actorId);

        return new QuestionResponse(
            question.Id,
            question.QuizId,
            question.Text,
            normalizedOptions,
            question.CorrectOptionIndex,
            question.TimeLimitSeconds,
            question.BasePoints,
            question.OrderIndex);
    }

    public async Task<QuestionResponse> UpdateQuestionAsync(
        Guid quizId,
        Guid questionId,
        Guid actorId,
        bool isAdmin,
        UpdateQuestionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var quiz = await dbContext.Quizzes
            .FirstOrDefaultAsync(q => q.Id == quizId, cancellationToken);

        if (quiz is null)
        {
            throw new NotFoundException($"Quiz with ID '{quizId}' was not found.");
        }

        EnsureOwnership(quiz.CreatorId, actorId, isAdmin, "modify questions in");

        var questions = await dbContext.Questions
            .Where(q => q.QuizId == quizId)
            .OrderBy(q => q.OrderIndex)
            .ThenBy(q => q.Id)
            .ToListAsync(cancellationToken);

        var question = questions.FirstOrDefault(q => q.Id == questionId);
        if (question is null)
        {
            throw new NotFoundException($"Question with ID '{questionId}' was not found in quiz '{quizId}'.");
        }

        var normalizedOptions = NormalizeOptions(request.Options);
        question.Text = request.Text.Trim();
        question.OptionsJson = JsonSerializer.Serialize(normalizedOptions);
        question.CorrectOptionIndex = request.CorrectOptionIndex;
        question.TimeLimitSeconds = request.TimeLimitSeconds;
        question.BasePoints = request.BasePoints;

        if (request.OrderIndex.HasValue)
        {
            questions.Remove(question);
            var targetIndex = Math.Clamp(request.OrderIndex.Value, 0, questions.Count);
            questions.Insert(targetIndex, question);
            NormalizeOrderIndexes(questions);
        }

        quiz.UpdatedAt = timeProvider.GetUtcNow();

        await dbContext.SaveChangesAsync(cancellationToken);

        if (quiz.IsPublished)
        {
            quizListCache.Invalidate();
        }

        logger.LogInformation(
            "Updated question {QuestionId} in quiz {QuizId} (order index {OrderIndex}) by actor {ActorId}",
            question.Id,
            quizId,
            question.OrderIndex,
            actorId);

        return new QuestionResponse(
            question.Id,
            question.QuizId,
            question.Text,
            normalizedOptions,
            question.CorrectOptionIndex,
            question.TimeLimitSeconds,
            question.BasePoints,
            question.OrderIndex);
    }

    public async Task DeleteQuestionAsync(
        Guid quizId,
        Guid questionId,
        Guid actorId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var quiz = await dbContext.Quizzes
            .FirstOrDefaultAsync(q => q.Id == quizId, cancellationToken);

        if (quiz is null)
        {
            throw new NotFoundException($"Quiz with ID '{quizId}' was not found.");
        }

        EnsureOwnership(quiz.CreatorId, actorId, isAdmin, "delete questions from");

        var questions = await dbContext.Questions
            .Where(q => q.QuizId == quizId)
            .OrderBy(q => q.OrderIndex)
            .ThenBy(q => q.Id)
            .ToListAsync(cancellationToken);

        var question = questions.FirstOrDefault(q => q.Id == questionId);
        if (question is null)
        {
            throw new NotFoundException($"Question with ID '{questionId}' was not found in quiz '{quizId}'.");
        }

        if (quiz.IsPublished && questions.Count <= 1)
        {
            throw new ConflictException(
                "Cannot delete the last question of a published quiz. Unpublish the quiz first or add another question.");
        }

        var hasAnswers = await dbContext.PlayerAnswers
            .AsNoTracking()
            .AnyAsync(a => a.QuestionId == questionId, cancellationToken);

        if (hasAnswers)
        {
            throw new ConflictException(
                "Cannot delete a question that already has recorded player answers.");
        }

        questions.Remove(question);
        dbContext.Questions.Remove(question);
        NormalizeOrderIndexes(questions);
        quiz.UpdatedAt = timeProvider.GetUtcNow();

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            throw new ConflictException(
                "Cannot delete a question that already has recorded player answers.");
        }

        if (quiz.IsPublished)
        {
            quizListCache.Invalidate();
        }

        logger.LogInformation(
            "Deleted question {QuestionId} from quiz {QuizId} by actor {ActorId} and compacted {RemainingCount} remaining question(s)",
            questionId,
            quizId,
            actorId,
            questions.Count);
    }

    private static void EnsureCanViewQuizQuestions(
        Guid creatorId,
        bool isPublished,
        Guid quizId,
        Guid? currentUserId,
        bool isAdmin)
    {
        if (!isPublished && !isAdmin && creatorId != currentUserId)
        {
            if (!currentUserId.HasValue)
            {
                // Avoid leaking existence of private draft quizzes to anonymous callers.
                throw new NotFoundException($"Quiz with ID '{quizId}' was not found.");
            }

            throw new ForbiddenException("You do not have permission to view questions for this draft quiz.");
        }
    }

    private static void EnsureOwnership(Guid ownerId, Guid actorId, bool isAdmin, string action)
    {
        if (!isAdmin && ownerId != actorId)
        {
            throw new ForbiddenException($"You do not have permission to {action} this quiz.");
        }
    }

    private static void NormalizeOrderIndexes(List<Question> orderedQuestions)
    {
        for (var i = 0; i < orderedQuestions.Count; i++)
        {
            if (orderedQuestions[i].OrderIndex != i)
            {
                orderedQuestions[i].OrderIndex = i;
            }
        }
    }

    private static string[] NormalizeOptions(IReadOnlyList<string> options)
    {
        return options.Select(option => option.Trim()).ToArray();
    }

    private static QuestionResponse MapToResponse(Question question, bool includeAnswer)
    {
        return new QuestionResponse(
            question.Id,
            question.QuizId,
            question.Text,
            ParseOptions(question.OptionsJson),
            includeAnswer ? question.CorrectOptionIndex : null,
            question.TimeLimitSeconds,
            question.BasePoints,
            question.OrderIndex);
    }

    private static IReadOnlyList<string> ParseOptions(string optionsJson)
    {
        if (string.IsNullOrWhiteSpace(optionsJson))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<string[]>(optionsJson) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
