using FluentValidation;
using QuizPulse.Api.DTOs.Quizzes;

namespace QuizPulse.Api.Validators.Quizzes;

public sealed class QuizQueryParametersValidator : AbstractValidator<QuizQueryParameters>
{
    public QuizQueryParametersValidator()
    {
        RuleFor(x => x.Search)
            .MaximumLength(QuizValidationRules.SearchMaxLength)
            .When(x => x.Search is not null)
            .WithMessage($"Search query must not exceed {QuizValidationRules.SearchMaxLength} characters.");

        RuleFor(x => x.Difficulty)
            .Must(QuizValidationRules.BeValidDifficulty)
            .When(x => !string.IsNullOrWhiteSpace(x.Difficulty))
            .WithMessage(QuizValidationRules.AllowedDifficultiesMessage);

        RuleFor(x => x.TagId)
            .GreaterThan(0)
            .When(x => x.TagId.HasValue)
            .WithMessage("TagId must be a positive integer.");

        RuleFor(x => x.Tag)
            .MaximumLength(QuizValidationRules.TagNameMaxLength)
            .When(x => x.Tag is not null)
            .WithMessage($"Tag filter must not exceed {QuizValidationRules.TagNameMaxLength} characters.");

        RuleFor(x => x.SortBy)
            .Must(QuizValidationRules.BeValidSortField)
            .WithMessage(QuizValidationRules.AllowedSortFieldsMessage);

        RuleFor(x => x.SortDirection)
            .Must(QuizValidationRules.BeValidSortDirection)
            .WithMessage("SortDirection must be either 'asc' or 'desc'.");

        RuleFor(x => x.Page)
            .GreaterThanOrEqualTo(1)
            .WithMessage("Page must be at least 1.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, QuizValidationRules.MaxPageSize)
            .WithMessage($"PageSize must be between 1 and {QuizValidationRules.MaxPageSize}.");
    }
}
