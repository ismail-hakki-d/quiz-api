using FluentValidation;
using QuizPulse.Api.DTOs.Answers;

namespace QuizPulse.Api.Validators.Answers;

public sealed class SubmitAnswerRequestValidator : AbstractValidator<SubmitAnswerRequest>
{
    public SubmitAnswerRequestValidator()
    {
        RuleFor(x => x.QuestionId)
            .NotEmpty()
            .WithMessage("A valid QuestionId is required.");

        RuleFor(x => x.SelectedOptionIndex)
            .GreaterThanOrEqualTo(0)
            .WithMessage("SelectedOptionIndex must be zero or greater.");

        // Upper time-limit expiry is enforced in AnswerService as 409 Conflict (expired answer).
        RuleFor(x => x.ResponseTimeMs)
            .GreaterThanOrEqualTo(0)
            .WithMessage("ResponseTimeMs cannot be negative.");
    }
}
