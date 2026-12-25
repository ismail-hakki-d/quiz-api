using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using QuizPulse.Api.Entities;
using QuizPulse.Api.Entities.Enums;
using QuizPulse.Api.Options;

namespace QuizPulse.Api.Data;

public sealed class DbSeeder(
    AppDbContext dbContext,
    IPasswordHasher<User> passwordHasher,
    IOptions<SeedOptions> seedOptions,
    ILogger<DbSeeder> logger)
{
    private static readonly DateTimeOffset SeedTimestamp = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private static readonly SeedUserDefinition[] SampleUsers =
    [
        new("admin", "admin@quizpulse.local", UserRole.Admin),
        new("creator_ada", "ada@quizpulse.local", UserRole.Creator),
        new("player_leo", "leo@quizpulse.local", UserRole.Player)
    ];

    private static readonly string[] SampleTags =
    [
        "C#",
        "ASP.NET Core",
        "PostgreSQL",
        "Databases",
        "Algorithms",
        "Web Security"
    ];

    private static readonly SeedQuizDefinition[] SampleQuizzes =
    [
        new(
            CreatorEmail: "ada@quizpulse.local",
            Title: "ASP.NET Core 10 & REST API Fundamentals",
            Description: "Core concepts covering controllers, HTTP status codes, options pattern, RFC 9457 error handling, and JWT security.",
            Difficulty: QuizDifficulty.Medium,
            IsPublished: true,
            TagNames: ["C#", "ASP.NET Core", "Web Security"],
            Questions:
            [
                new(
                    "Which HTTP status code best represents a duplicate resource conflict such as registering an existing email?",
                    ["400 Bad Request", "403 Forbidden", "409 Conflict", "422 Unprocessable Content"],
                    CorrectOptionIndex: 2,
                    TimeLimitSeconds: 20,
                    BasePoints: 1000),
                new(
                    "Which interface enables centralized exception-to-ProblemDetails handling in ASP.NET Core 10?",
                    ["IExceptionHandler", "IActionFilter", "IResultFilter", "IEndpointFilter"],
                    CorrectOptionIndex: 0,
                    TimeLimitSeconds: 25,
                    BasePoints: 1000),
                new(
                    "What standard defines the JSON format used by Problem Details error responses?",
                    ["RFC 6749", "RFC 7519", "RFC 9110", "RFC 9457"],
                    CorrectOptionIndex: 3,
                    TimeLimitSeconds: 25,
                    BasePoints: 1200),
                new(
                    "Where should sensitive Development credentials like JWT signing keys be stored locally?",
                    ["appsettings.json", "appsettings.Development.json", ".NET User Secrets", "Program.cs"],
                    CorrectOptionIndex: 2,
                    TimeLimitSeconds: 20,
                    BasePoints: 1000),
                new(
                    "Which attribute enforces explicit controller-based API conventions such as automatic model-state 400 responses?",
                    ["[ApiController]", "[HttpGet]", "[AllowAnonymous]", "[NonAction]"],
                    CorrectOptionIndex: 0,
                    TimeLimitSeconds: 20,
                    BasePoints: 1000)
            ]),
        new(
            CreatorEmail: "ada@quizpulse.local",
            Title: "PostgreSQL & EF Core Essentials",
            Description: "Schema modeling, indexes, concurrency tokens, jsonb columns, and migration safety with Npgsql and EF Core 10.",
            Difficulty: QuizDifficulty.Hard,
            IsPublished: true,
            TagNames: ["PostgreSQL", "Databases", "C#"],
            Questions:
            [
                new(
                    "Which PostgreSQL system column does Npgsql use by default when a uint property is configured with IsRowVersion()?",
                    ["ctid", "xmin", "oid", "xmax"],
                    CorrectOptionIndex: 1,
                    TimeLimitSeconds: 30,
                    BasePoints: 1200),
                new(
                    "Which PostgreSQL column type stores binary-parsed JSON documents supporting indexing?",
                    ["text", "varchar", "jsonb", "bytea"],
                    CorrectOptionIndex: 2,
                    TimeLimitSeconds: 20,
                    BasePoints: 1000),
                new(
                    "How does EF Core prevent duplicate quiz-tag associations on a join entity?",
                    ["Composite primary key (QuizId, TagId)", "Nullable foreign key", "Client-side sorting", "Cascade delete"],
                    CorrectOptionIndex: 0,
                    TimeLimitSeconds: 25,
                    BasePoints: 1000),
                new(
                    "Which delete behavior avoids accidentally wiping historical quizzes when a creator user record is targeted for deletion?",
                    ["DeleteBehavior.Cascade", "DeleteBehavior.Restrict", "DeleteBehavior.ClientCascade", "DeleteBehavior.SetNull"],
                    CorrectOptionIndex: 1,
                    TimeLimitSeconds: 25,
                    BasePoints: 1200)
            ]),
        new(
            CreatorEmail: "ada@quizpulse.local",
            Title: "Data Structures Warmup",
            Description: "Draft quiz covering fundamental algorithmic complexity and collection lookups.",
            Difficulty: QuizDifficulty.Easy,
            IsPublished: false,
            TagNames: ["Algorithms"],
            Questions:
            [
                new(
                    "What is the average-case lookup time complexity of a hash table / Dictionary<TKey, TValue>?",
                    ["O(1)", "O(log n)", "O(n)", "O(n log n)"],
                    CorrectOptionIndex: 0,
                    TimeLimitSeconds: 20,
                    BasePoints: 800),
                new(
                    "Which data structure follows Last-In, First-Out (LIFO) ordering?",
                    ["Queue", "Stack", "Heap", "Graph"],
                    CorrectOptionIndex: 1,
                    TimeLimitSeconds: 15,
                    BasePoints: 800),
                new(
                    "What is the worst-case time complexity of binary search on a sorted array?",
                    ["O(1)", "O(log n)", "O(n)", "O(n^2)"],
                    CorrectOptionIndex: 1,
                    TimeLimitSeconds: 20,
                    BasePoints: 800)
            ])
    ];

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (dbContext.Database.IsRelational())
        {
            await dbContext.Database.MigrateAsync(cancellationToken);
        }

        var (usersByEmail, addedUsers) = await SeedUsersAsync(cancellationToken);
        var (tagsByName, addedTags) = await SeedTagsAsync(cancellationToken);
        var (addedQuizzes, addedQuizTags, addedQuestions) = await SeedQuizzesAsync(usersByEmail, tagsByName, cancellationToken);

        logger.LogInformation(
            "Database seeding completed. Added {Users} users, {Tags} tags, {Quizzes} quizzes, {QuizTags} quiz-tag links, and {Questions} questions.",
            addedUsers,
            addedTags,
            addedQuizzes,
            addedQuizTags,
            addedQuestions);
    }

    private async Task<(Dictionary<string, User> UsersByEmail, int AddedCount)> SeedUsersAsync(
        CancellationToken cancellationToken)
    {
        var existingUsers = await dbContext.Users
            .ToListAsync(cancellationToken);

        var usersByEmail = existingUsers.ToDictionary(u => u.Email, StringComparer.OrdinalIgnoreCase);
        var existingUsernames = existingUsers
            .Select(u => u.Username)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var configuredPassword = seedOptions.Value.DefaultPassword;
        var hasConfiguredPassword = !string.IsNullOrWhiteSpace(configuredPassword);
        var missingUsers = SampleUsers
            .Where(u => !usersByEmail.ContainsKey(u.Email) && !existingUsernames.Contains(u.Username))
            .ToList();

        if (missingUsers.Count > 0 && !hasConfiguredPassword)
        {
            logger.LogWarning(
                "Seed:DefaultPassword is not configured; newly seeded users will receive random password hashes. " +
                "Configure Seed:DefaultPassword via User Secrets or environment variables for interactive login.");
        }

        var addedCount = 0;
        foreach (var definition in missingUsers)
        {
            var user = new User
            {
                Username = definition.Username,
                Email = definition.Email,
                Role = definition.Role,
                CreatedAt = SeedTimestamp
            };

            var rawPassword = hasConfiguredPassword
                ? configuredPassword!
                : Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));

            user.PasswordHash = passwordHasher.HashPassword(user, rawPassword);

            dbContext.Users.Add(user);
            usersByEmail[user.Email] = user;
            existingUsernames.Add(user.Username);
            addedCount++;
        }

        if (addedCount > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return (usersByEmail, addedCount);
    }

    private async Task<(Dictionary<string, Tag> TagsByName, int AddedCount)> SeedTagsAsync(
        CancellationToken cancellationToken)
    {
        var existingTags = await dbContext.Tags
            .ToListAsync(cancellationToken);

        var tagsByName = existingTags.ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);
        var addedCount = 0;

        foreach (var tagName in SampleTags)
        {
            if (tagsByName.ContainsKey(tagName))
            {
                continue;
            }

            var tag = new Tag { Name = tagName };
            dbContext.Tags.Add(tag);
            tagsByName[tag.Name] = tag;
            addedCount++;
        }

        if (addedCount > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return (tagsByName, addedCount);
    }

    private async Task<(int AddedQuizzes, int AddedQuizTags, int AddedQuestions)> SeedQuizzesAsync(
        Dictionary<string, User> usersByEmail,
        Dictionary<string, Tag> tagsByName,
        CancellationToken cancellationToken)
    {
        var existingQuizzes = await dbContext.Quizzes
            .Include(q => q.QuizTags)
            .Include(q => q.Questions)
            .ToListAsync(cancellationToken);

        var quizzesByKey = existingQuizzes.ToDictionary(
            q => (q.CreatorId, Title: q.Title.ToLowerInvariant()));

        var addedQuizzes = 0;
        var addedQuizTags = 0;
        var addedQuestions = 0;

        foreach (var definition in SampleQuizzes)
        {
            if (!usersByEmail.TryGetValue(definition.CreatorEmail, out var creator))
            {
                logger.LogWarning(
                    "Skipping seeded quiz '{QuizTitle}' because creator '{CreatorEmail}' was not found.",
                    definition.Title,
                    definition.CreatorEmail);
                continue;
            }

            var quizKey = (creator.Id, definition.Title.ToLowerInvariant());
            if (!quizzesByKey.TryGetValue(quizKey, out var quiz))
            {
                quiz = new Quiz
                {
                    CreatorId = creator.Id,
                    Title = definition.Title,
                    Description = definition.Description,
                    Difficulty = definition.Difficulty,
                    IsPublished = definition.IsPublished,
                    CreatedAt = SeedTimestamp
                };

                dbContext.Quizzes.Add(quiz);
                quizzesByKey[quizKey] = quiz;
                addedQuizzes++;
            }

            var existingTagIds = quiz.QuizTags.Select(qt => qt.TagId).ToHashSet();
            foreach (var tagName in definition.TagNames)
            {
                if (!tagsByName.TryGetValue(tagName, out var tag) || existingTagIds.Contains(tag.Id))
                {
                    continue;
                }

                dbContext.QuizTags.Add(new QuizTag
                {
                    QuizId = quiz.Id,
                    TagId = tag.Id
                });
                existingTagIds.Add(tag.Id);
                addedQuizTags++;
            }

            var existingOrderIndexes = quiz.Questions.Select(q => q.OrderIndex).ToHashSet();
            for (var index = 0; index < definition.Questions.Length; index++)
            {
                if (existingOrderIndexes.Contains(index))
                {
                    continue;
                }

                var question = definition.Questions[index];
                dbContext.Questions.Add(new Question
                {
                    QuizId = quiz.Id,
                    Text = question.Text,
                    OptionsJson = JsonSerializer.Serialize(question.Options),
                    CorrectOptionIndex = question.CorrectOptionIndex,
                    TimeLimitSeconds = question.TimeLimitSeconds,
                    BasePoints = question.BasePoints,
                    OrderIndex = index
                });
                existingOrderIndexes.Add(index);
                addedQuestions++;
            }
        }

        if (addedQuizzes > 0 || addedQuizTags > 0 || addedQuestions > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return (addedQuizzes, addedQuizTags, addedQuestions);
    }

    private sealed record SeedUserDefinition(string Username, string Email, UserRole Role);

    private sealed record SeedQuizDefinition(
        string CreatorEmail,
        string Title,
        string Description,
        QuizDifficulty Difficulty,
        bool IsPublished,
        string[] TagNames,
        SeedQuestionDefinition[] Questions);

    private sealed record SeedQuestionDefinition(
        string Text,
        string[] Options,
        int CorrectOptionIndex,
        int TimeLimitSeconds,
        int BasePoints);
}
