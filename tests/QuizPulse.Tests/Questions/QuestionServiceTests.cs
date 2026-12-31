using Microsoft.Extensions.Logging.Abstractions;
using QuizPulse.Api.DTOs.Questions;
using QuizPulse.Api.Entities;
using QuizPulse.Api.Entities.Enums;
using QuizPulse.Api.Exceptions;
using QuizPulse.Api.Services.Questions;
using QuizPulse.Api.Validators.Questions;
using QuizPulse.Tests.Helpers;

namespace QuizPulse.Tests.Questions;

public sealed class QuestionServiceTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 31, 16, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetQuestions_HidesCorrectAnswerForNonOwnersAndShowsForOwnerAndAdmin()
    {
        await using var dbContext = TestDbContextFactory.Create();
        var (creator, quiz, question) = await SeedQuizWithSingleQuestionAsync(dbContext, isPublished: true);
        var service = new QuestionService(
            dbContext,
            new SpyQuizListCache(),
            new FixedTimeProvider(BaseTime),
            NullLogger<QuestionService>.Instance);

        var anonList = await service.GetQuestionsAsync(quiz.Id, currentUserId: null, isAdmin: false);
        var playerList = await service.GetQuestionsAsync(quiz.Id, currentUserId: Guid.NewGuid(), isAdmin: false);
        var ownerSingle = await service.GetQuestionByIdAsync(quiz.Id, question.Id, creator.Id, isAdmin: false);
        var adminSingle = await service.GetQuestionByIdAsync(quiz.Id, question.Id, Guid.NewGuid(), isAdmin: true);

        Assert.Null(Assert.Single(anonList).CorrectOptionIndex);
        Assert.Null(Assert.Single(playerList).CorrectOptionIndex);
        Assert.Equal(1, ownerSingle.CorrectOptionIndex);
        Assert.Equal(1, adminSingle.CorrectOptionIndex);
    }

    [Fact]
    public async Task DeleteQuestion_PreventsRemovingLastQuestionOfPublishedQuizAndCompactsOrder()
    {
        await using var dbContext = TestDbContextFactory.Create();
        var (creator, quiz, first) = await SeedQuizWithSingleQuestionAsync(dbContext, isPublished: true);
        var cache = new SpyQuizListCache();
        var service = new QuestionService(
            dbContext,
            cache,
            new FixedTimeProvider(BaseTime),
            NullLogger<QuestionService>.Instance);

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.DeleteQuestionAsync(quiz.Id, first.Id, creator.Id, isAdmin: false));

        var second = await service.CreateQuestionAsync(
            quiz.Id,
            creator.Id,
            isAdmin: false,
            new CreateQuestionRequest("Second question?", ["X", "Y"], 0, 20, 500, OrderIndex: 0));

        Assert.Equal(0, second.OrderIndex);
        Assert.Equal(1, cache.InvalidateCalls);

        await service.DeleteQuestionAsync(quiz.Id, second.Id, creator.Id, isAdmin: false);

        var remaining = await service.GetQuestionsAsync(quiz.Id, creator.Id, isAdmin: false);
        var only = Assert.Single(remaining);
        Assert.Equal(first.Id, only.Id);
        Assert.Equal(0, only.OrderIndex);
        Assert.Equal(2, cache.InvalidateCalls);
    }

    [Fact]
    public async Task DeleteQuestion_BlocksQuestionWithRecordedAnswers()
    {
        await using var dbContext = TestDbContextFactory.Create();
        var (creator, quiz, first) = await SeedQuizWithSingleQuestionAsync(dbContext, isPublished: false);
        dbContext.PlayerAnswers.Add(new PlayerAnswer
        {
            Id = Guid.NewGuid(),
            ParticipantId = Guid.NewGuid(),
            QuestionId = first.Id,
            SelectedOptionIndex = 1,
            IsCorrect = true,
            ResponseTimeMs = 1500,
            Points = 950
        });
        await dbContext.SaveChangesAsync();

        var service = new QuestionService(
            dbContext,
            new SpyQuizListCache(),
            new FixedTimeProvider(BaseTime),
            NullLogger<QuestionService>.Instance);

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.DeleteQuestionAsync(quiz.Id, first.Id, creator.Id, isAdmin: false));
    }

    [Fact]
    public void CreateQuestionValidator_RejectsDuplicateOptionsAndInvalidBounds()
    {
        var validator = new CreateQuestionRequestValidator();
        Assert.True(validator.Validate(new CreateQuestionRequest("What is 2+2?", ["3", "4", "5"], 1, 15, 1000)).IsValid);

        var invalid = validator.Validate(new CreateQuestionRequest("No", ["A", "a"], 5, 2, 50, OrderIndex: -1));
        Assert.False(invalid.IsValid);
        Assert.Contains(invalid.Errors, e => e.PropertyName == nameof(CreateQuestionRequest.Text));
        Assert.Contains(invalid.Errors, e => e.PropertyName == nameof(CreateQuestionRequest.Options));
        Assert.Contains(invalid.Errors, e => e.PropertyName == nameof(CreateQuestionRequest.CorrectOptionIndex));
        Assert.Contains(invalid.Errors, e => e.PropertyName == nameof(CreateQuestionRequest.TimeLimitSeconds));
        Assert.Contains(invalid.Errors, e => e.PropertyName == nameof(CreateQuestionRequest.BasePoints));
        Assert.Contains(invalid.Errors, e => e.PropertyName == nameof(CreateQuestionRequest.OrderIndex));
    }

    private static async Task<(User Creator, Quiz Quiz, Question Question)> SeedQuizWithSingleQuestionAsync(
        QuizPulse.Api.Data.AppDbContext dbContext,
        bool isPublished)
    {
        var creator = new User
        {
            Id = Guid.NewGuid(),
            Username = "creator_q",
            Email = $"creator-q-{Guid.NewGuid():N}@example.com",
            PasswordHash = "hash",
            Role = UserRole.Creator,
            CreatedAt = BaseTime
        };
        var quiz = new Quiz
        {
            Id = Guid.NewGuid(),
            CreatorId = creator.Id,
            Creator = creator,
            Title = "ASP.NET Quiz",
            Difficulty = QuizDifficulty.Easy,
            IsPublished = isPublished,
            CreatedAt = BaseTime
        };
        var question = new Question
        {
            Id = Guid.NewGuid(),
            QuizId = quiz.Id,
            Text = "Default HTTP status for CreatedAtAction?",
            OptionsJson = "[\"200\",\"201\",\"204\"]",
            CorrectOptionIndex = 1,
            TimeLimitSeconds = 20,
            BasePoints = 1000,
            OrderIndex = 0
        };

        dbContext.Users.Add(creator);
        dbContext.Quizzes.Add(quiz);
        dbContext.Questions.Add(question);
        await dbContext.SaveChangesAsync();

        return (creator, quiz, question);
    }
}
