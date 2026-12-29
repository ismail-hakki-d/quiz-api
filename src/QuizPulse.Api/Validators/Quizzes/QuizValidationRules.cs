using QuizPulse.Api.Entities.Enums;

namespace QuizPulse.Api.Validators.Quizzes;

internal static class QuizValidationRules
{
    public const int TitleMinLength = 3;
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 2000;
    public const int MaxTagsPerQuiz = 10;
    public const int SearchMaxLength = 100;
    public const int TagNameMaxLength = 64;
    public const int MaxPageSize = 50;

    private static readonly HashSet<string> ValidDifficulties =
        new(Enum.GetNames<QuizDifficulty>(), StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> ValidSortFields =
        new(["createdAt", "title", "difficulty", "questionCount"], StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> ValidSortDirections =
        new(["asc", "desc"], StringComparer.OrdinalIgnoreCase);

    public static string AllowedDifficultiesMessage =>
        $"Difficulty must be one of: {string.Join(", ", Enum.GetNames<QuizDifficulty>())}.";

    public static string AllowedSortFieldsMessage =>
        "SortBy must be one of: createdAt, title, difficulty, questionCount.";

    public static bool BeValidDifficulty(string? difficulty)
    {
        return !string.IsNullOrWhiteSpace(difficulty)
            && ValidDifficulties.Contains(difficulty.Trim());
    }

    public static bool HaveValidTagIds(IReadOnlyList<int>? tagIds)
    {
        return tagIds is null || tagIds.All(id => id > 0);
    }

    public static bool HaveUniqueTagIds(IReadOnlyList<int>? tagIds)
    {
        return tagIds is null || tagIds.Distinct().Count() == tagIds.Count;
    }

    public static bool BeValidSortField(string? sortBy)
    {
        return !string.IsNullOrWhiteSpace(sortBy)
            && ValidSortFields.Contains(sortBy.Trim());
    }

    public static bool BeValidSortDirection(string? sortDirection)
    {
        return !string.IsNullOrWhiteSpace(sortDirection)
            && ValidSortDirections.Contains(sortDirection.Trim());
    }
}
