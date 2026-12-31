namespace QuizPulse.Api.Validators.Questions;

internal static class QuestionValidationRules
{
    public const int TextMinLength = 3;
    public const int TextMaxLength = 1000;
    public const int MinOptions = 2;
    public const int MaxOptions = 4;
    public const int OptionMaxLength = 300;
    public const int MinTimeLimitSeconds = 5;
    public const int MaxTimeLimitSeconds = 300;
    public const int MinBasePoints = 100;
    public const int MaxBasePoints = 10_000;

    public static bool HaveValidTextLength(string? text)
    {
        return text is not null
            && text.Trim().Length is >= TextMinLength and <= TextMaxLength;
    }

    public static bool HaveValidOptionCount(IReadOnlyList<string>? options)
    {
        return options is not null
            && options.Count is >= MinOptions and <= MaxOptions;
    }

    public static bool HaveNonEmptyOptions(IReadOnlyList<string>? options)
    {
        return options is not null
            && options.All(option => !string.IsNullOrWhiteSpace(option));
    }

    public static bool HaveValidOptionLengths(IReadOnlyList<string>? options)
    {
        return options is not null
            && options.All(option => option is not null && option.Trim().Length <= OptionMaxLength);
    }

    public static bool HaveUniqueOptions(IReadOnlyList<string>? options)
    {
        if (options is null)
        {
            return false;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var option in options)
        {
            if (option is null || !seen.Add(option.Trim()))
            {
                return false;
            }
        }

        return true;
    }

    public static bool BeValidCorrectOptionIndex(int correctOptionIndex, IReadOnlyList<string>? options)
    {
        return options is not null
            && options.Count > 0
            && correctOptionIndex >= 0
            && correctOptionIndex < options.Count;
    }
}
