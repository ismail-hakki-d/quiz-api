using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using QuizPulse.Api.DTOs.Common;
using QuizPulse.Api.DTOs.Quizzes;
using QuizPulse.Api.Entities;
using QuizPulse.Api.Entities.Enums;
using QuizPulse.Api.Exceptions;
using QuizPulse.Api.Services.Quizzes;
using QuizPulse.Api.Validators.Quizzes;
using QuizPulse.Tests.Helpers;

namespace QuizPulse.Tests.Quizzes;

public sealed class QuizServiceTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 31, 16, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task SetPublishStatus_RejectsQuizWithoutQuestionsAndKeepsCacheIntact()
    {
        await using var dbContext = TestDbContextFactory.Create();
        var cache = new SpyQuizListCache();
        var time = new FixedTimeProvider(BaseTime);
        var (creator, quiz) = await SeedCreatorAndQuizAsync(dbContext, isPublished: false, questionCount: 0);
        var service = new QuizService(dbContext, cache, time, NullLogger<QuizService>.Instance);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            service.SetPublishStatusAsync(quiz.Id, creator.Id, isAdmin: false, new PublishQuizRequest(true)));

        Assert.False(quiz.IsPublished);
        Assert.Equal(0, cache.InvalidateCalls);
    }

    [Fact]
    public async Task SetPublishStatus_PublishesIdempotentlyAndInvalidatesCacheOnlyOnChange()
    {
        await using var dbContext = TestDbContextFactory.Create();
        var cache = new SpyQuizListCache();
        var time = new FixedTimeProvider(BaseTime);
        var (creator, quiz) = await SeedCreatorAndQuizAsync(dbContext, isPublished: false, questionCount: 1);
        var service = new QuizService(dbContext, cache, time, NullLogger<QuizService>.Instance);

        var published = await service.SetPublishStatusAsync(
            quiz.Id,
            creator.Id,
            isAdmin: false,
            new PublishQuizRequest(true));

        Assert.True(published.IsPublished);
        Assert.Equal(BaseTime, published.UpdatedAt);
        Assert.Equal(1, cache.InvalidateCalls);

        time.Advance(TimeSpan.FromMinutes(10));
        var repeated = await service.SetPublishStatusAsync(
            quiz.Id,
            creator.Id,
            isAdmin: false,
            new PublishQuizRequest(true));

        Assert.True(repeated.IsPublished);
        Assert.Equal(BaseTime, repeated.UpdatedAt);
        Assert.Equal(1, cache.InvalidateCalls);

        var unpublished = await service.SetPublishStatusAsync(
            quiz.Id,
            creator.Id,
            isAdmin: false,
            new PublishQuizRequest(false));

        Assert.False(unpublished.IsPublished);
        Assert.Equal(BaseTime.AddMinutes(10), unpublished.UpdatedAt);
        Assert.Equal(2, cache.InvalidateCalls);
    }

    [Fact]
    public async Task SetPublishStatus_EnforcesOwnershipAndAllowsAdmin()
    {
        await using var dbContext = TestDbContextFactory.Create();
        var cache = new SpyQuizListCache();
        var time = new FixedTimeProvider(BaseTime);
        var (_, quiz) = await SeedCreatorAndQuizAsync(dbContext, isPublished: false, questionCount: 1);
        var otherCreatorId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var service = new QuizService(dbContext, cache, time, NullLogger<QuizService>.Instance);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.SetPublishStatusAsync(quiz.Id, otherCreatorId, isAdmin: false, new PublishQuizRequest(true)));

        var adminResult = await service.SetPublishStatusAsync(
            quiz.Id,
            adminId,
            isAdmin: true,
            new PublishQuizRequest(true));

        Assert.True(adminResult.IsPublished);
        Assert.Equal(1, cache.InvalidateCalls);
    }

    [Fact]
    public async Task GetQuizById_ProtectsDraftVisibilityByCallerIdentity()
    {
        await using var dbContext = TestDbContextFactory.Create();
        var (creator, draftQuiz) = await SeedCreatorAndQuizAsync(dbContext, isPublished: false, questionCount: 1);
        var service = new QuizService(
            dbContext,
            new SpyQuizListCache(),
            new FixedTimeProvider(BaseTime),
            NullLogger<QuizService>.Instance);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.GetQuizByIdAsync(draftQuiz.Id, currentUserId: null, isAdmin: false));

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.GetQuizByIdAsync(draftQuiz.Id, currentUserId: Guid.NewGuid(), isAdmin: false));

        var ownerView = await service.GetQuizByIdAsync(draftQuiz.Id, creator.Id, isAdmin: false);
        Assert.Equal(draftQuiz.Id, ownerView.Id);

        var adminView = await service.GetQuizByIdAsync(draftQuiz.Id, Guid.NewGuid(), isAdmin: true);
        Assert.Equal(draftQuiz.Id, adminView.Id);
    }

    [Fact]
    public async Task CreateQuiz_ValidatesMissingTagsAndStartsAsDraft()
    {
        await using var dbContext = TestDbContextFactory.Create();
        var creator = new User
        {
            Id = Guid.NewGuid(),
            Username = "creator_one",
            Email = "creator@example.com",
            PasswordHash = "hash",
            Role = UserRole.Creator,
            CreatedAt = BaseTime
        };
        var tag = new Tag { Id = 7, Name = "C#" };
        dbContext.Users.Add(creator);
        dbContext.Tags.Add(tag);
        await dbContext.SaveChangesAsync();

        var service = new QuizService(
            dbContext,
            new SpyQuizListCache(),
            new FixedTimeProvider(BaseTime),
            NullLogger<QuizService>.Instance);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            service.CreateQuizAsync(creator.Id, new CreateQuizRequest("Missing Tag Quiz", "Desc", "Easy", [999])));

        var created = await service.CreateQuizAsync(
            creator.Id,
            new CreateQuizRequest("  .NET 10 Fundamentals  ", "  Core concepts  ", "Medium", [7]));

        Assert.False(created.IsPublished);
        Assert.Equal(".NET 10 Fundamentals", created.Title);
        Assert.Equal("Core concepts", created.Description);
        Assert.Equal("Medium", created.Difficulty);
        Assert.Single(created.Tags);
        Assert.Equal("C#", created.Tags[0].Name);
    }

    [Fact]
    public async Task DeleteQuiz_BlocksQuizWithExistingGameSession()
    {
        await using var dbContext = TestDbContextFactory.Create();
        var (creator, quiz) = await SeedCreatorAndQuizAsync(dbContext, isPublished: true, questionCount: 1);
        dbContext.GameSessions.Add(new GameSession
        {
            Id = Guid.NewGuid(),
            QuizId = quiz.Id,
            HostId = creator.Id,
            JoinCode = "AB12CD",
            Status = SessionStatus.Waiting,
            CurrentQuestionIdx = -1,
            CreatedAt = BaseTime
        });
        await dbContext.SaveChangesAsync();

        var cache = new SpyQuizListCache();
        var service = new QuizService(
            dbContext,
            cache,
            new FixedTimeProvider(BaseTime),
            NullLogger<QuizService>.Instance);

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.DeleteQuizAsync(quiz.Id, creator.Id, isAdmin: false));
        Assert.Equal(0, cache.InvalidateCalls);
    }

    [Fact]
    public async Task QuizListCache_ServesCachedResultsUntilInvalidated()
    {
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var cache = new QuizListCache(memoryCache, NullLogger<QuizListCache>.Instance);
        var query = new QuizQueryParameters(Search: "ASP.NET", Page: 1, PageSize: 10);
        var factoryCalls = 0;

        Task<PagedResult<QuizSummaryResponse>> Factory(CancellationToken _)
        {
            factoryCalls++;
            return Task.FromResult(PagedResult<QuizSummaryResponse>.Create([], 1, 10, totalCount: factoryCalls));
        }

        var first = await cache.GetOrCreateAsync(query, Factory);
        var second = await cache.GetOrCreateAsync(query, Factory);

        Assert.Equal(1, factoryCalls);
        Assert.Equal(1, first.TotalCount);
        Assert.Equal(1, second.TotalCount);

        cache.Invalidate();
        var third = await cache.GetOrCreateAsync(query, Factory);

        Assert.Equal(2, factoryCalls);
        Assert.Equal(2, third.TotalCount);
    }

    [Fact]
    public void QuizValidators_EnforceTitleDifficultyTagsAndPaginationRules()
    {
        var createValidator = new CreateQuizRequestValidator();
        Assert.True(createValidator.Validate(new CreateQuizRequest("ASP.NET Core", null, "Hard", [1, 2])).IsValid);

        var invalidCreate = createValidator.Validate(new CreateQuizRequest("ab", null, "Impossible", [1, 1, -3]));
        Assert.False(invalidCreate.IsValid);
        Assert.Contains(invalidCreate.Errors, e => e.PropertyName == nameof(CreateQuizRequest.Title));
        Assert.Contains(invalidCreate.Errors, e => e.PropertyName == nameof(CreateQuizRequest.Difficulty));
        Assert.Contains(invalidCreate.Errors, e => e.PropertyName == nameof(CreateQuizRequest.TagIds));

        var queryValidator = new QuizQueryParametersValidator();
        Assert.True(queryValidator.Validate(new QuizQueryParameters(SortBy: "difficulty", SortDirection: "asc", Page: 1, PageSize: 20)).IsValid);

        var invalidQuery = queryValidator.Validate(new QuizQueryParameters(SortBy: "invalid", SortDirection: "up", Page: 0, PageSize: 51));
        Assert.False(invalidQuery.IsValid);
        Assert.Contains(invalidQuery.Errors, e => e.PropertyName == nameof(QuizQueryParameters.SortBy));
        Assert.Contains(invalidQuery.Errors, e => e.PropertyName == nameof(QuizQueryParameters.SortDirection));
        Assert.Contains(invalidQuery.Errors, e => e.PropertyName == nameof(QuizQueryParameters.Page));
        Assert.Contains(invalidQuery.Errors, e => e.PropertyName == nameof(QuizQueryParameters.PageSize));
    }

    private static async Task<(User Creator, Quiz Quiz)> SeedCreatorAndQuizAsync(
        QuizPulse.Api.Data.AppDbContext dbContext,
        bool isPublished,
        int questionCount)
    {
        var creator = new User
        {
            Id = Guid.NewGuid(),
            Username = "creator_ada",
            Email = $"creator-{Guid.NewGuid():N}@example.com",
            PasswordHash = "hash",
            Role = UserRole.Creator,
            CreatedAt = BaseTime
        };

        var quiz = new Quiz
        {
            Id = Guid.NewGuid(),
            CreatorId = creator.Id,
            Creator = creator,
            Title = "EF Core Mastery",
            Description = "Testing publish rules",
            Difficulty = QuizDifficulty.Medium,
            IsPublished = isPublished,
            CreatedAt = BaseTime
        };

        dbContext.Users.Add(creator);
        dbContext.Quizzes.Add(quiz);

        for (var i = 0; i < questionCount; i++)
        {
            dbContext.Questions.Add(new Question
            {
                Id = Guid.NewGuid(),
                QuizId = quiz.Id,
                Text = $"Question {i + 1}?",
                OptionsJson = "[\"A\",\"B\"]",
                CorrectOptionIndex = 0,
                TimeLimitSeconds = 20,
                BasePoints = 1000,
                OrderIndex = i
            });
        }

        await dbContext.SaveChangesAsync();
        return (creator, quiz);
    }
}
