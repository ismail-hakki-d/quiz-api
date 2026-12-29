using FluentValidation;
using QuizPulse.Api.DTOs.Quizzes;

namespace QuizPulse.Api.Validators.Quizzes;

public sealed class UpdateQuizRequestValidator : AbstractValidator<UpdateQuizRequest>
{
    public UpdateQuizRequestValidator()
    {
        RuleFor(x => x.Title)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Title is required.")
            .Must(title => title.Trim().Length is >= QuizValidationRules.TitleMinLength and <= QuizValidationRules.TitleMaxLength)
            .WithMessage($"Title must be between {QuizValidationRules.TitleMinLength} and {QuizValidationRules.TitleMaxLength} characters long.");

        RuleFor(x => x.Description)
            .MaximumLength(QuizValidationRules.DescriptionMaxLength)
            .When(x => x.Description is not null)
            .WithMessage($"Description must not exceed {QuizValidationRules.DescriptionMaxLength} characters.");

        RuleFor(x => x.Difficulty)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Difficulty is required.")
            .Must(QuizValidationRules.BeValidDifficulty)
            .WithMessage(QuizValidationRules.AllowedDifficultiesMessage);

        RuleFor(x => x.TagIds)
            .Cascade(CascadeMode.Stop)
            .Must(ids => ids!.Count <= QuizValidationRules.MaxTagsPerQuiz)
            .When(x => x.TagIds is not null)
            .WithMessage($"A quiz cannot have more than {QuizValidationRules.MaxTagsPerQuiz} tags.")
            .Must(QuizValidationRules.HaveValidTagIds)
            .When(x => x.TagIds is not null)
            .WithMessage("All tag IDs must be positive integers.")
            .Must(QuizValidationRules.HaveUniqueTagIds)
            .When(x => x.TagIds is not null)
            .WithMessage("Tag IDs must not contain duplicates.");
    }
}
