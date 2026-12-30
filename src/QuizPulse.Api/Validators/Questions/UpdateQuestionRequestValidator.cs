using FluentValidation;
using QuizPulse.Api.DTOs.Questions;

namespace QuizPulse.Api.Validators.Questions;

public sealed class UpdateQuestionRequestValidator : AbstractValidator<UpdateQuestionRequest>
{
    public UpdateQuestionRequestValidator()
    {
        RuleFor(x => x.Text)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Question text is required.")
            .Must(QuestionValidationRules.HaveValidTextLength)
            .WithMessage($"Question text must be between {QuestionValidationRules.TextMinLength} and {QuestionValidationRules.TextMaxLength} characters long.");

        RuleFor(x => x.Options)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Options are required.")
            .Must(QuestionValidationRules.HaveValidOptionCount)
            .WithMessage($"A question must have between {QuestionValidationRules.MinOptions} and {QuestionValidationRules.MaxOptions} options.")
            .Must(QuestionValidationRules.HaveNonEmptyOptions)
            .WithMessage("All options must be non-empty.")
            .Must(QuestionValidationRules.HaveValidOptionLengths)
            .WithMessage($"Each option must not exceed {QuestionValidationRules.OptionMaxLength} characters.")
            .Must(QuestionValidationRules.HaveUniqueOptions)
            .WithMessage("Options must be unique (case-insensitive).");

        RuleFor(x => x.CorrectOptionIndex)
            .Must((request, index) => QuestionValidationRules.BeValidCorrectOptionIndex(index, request.Options))
            .When(x => QuestionValidationRules.HaveValidOptionCount(x.Options))
            .WithMessage("CorrectOptionIndex must be a valid zero-based index within the options list.");

        RuleFor(x => x.TimeLimitSeconds)
            .InclusiveBetween(QuestionValidationRules.MinTimeLimitSeconds, QuestionValidationRules.MaxTimeLimitSeconds)
            .WithMessage($"TimeLimitSeconds must be between {QuestionValidationRules.MinTimeLimitSeconds} and {QuestionValidationRules.MaxTimeLimitSeconds}.");

        RuleFor(x => x.BasePoints)
            .InclusiveBetween(QuestionValidationRules.MinBasePoints, QuestionValidationRules.MaxBasePoints)
            .WithMessage($"BasePoints must be between {QuestionValidationRules.MinBasePoints} and {QuestionValidationRules.MaxBasePoints}.");

        RuleFor(x => x.OrderIndex)
            .GreaterThanOrEqualTo(0)
            .When(x => x.OrderIndex.HasValue)
            .WithMessage("OrderIndex must be zero or greater.");
    }
}
