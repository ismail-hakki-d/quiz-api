using FluentValidation;
using QuizPulse.Api.DTOs.Sessions;
using QuizPulse.Api.Entities.Enums;

namespace QuizPulse.Api.Validators.Sessions;

public sealed class UpdateSessionStatusRequestValidator : AbstractValidator<UpdateSessionStatusRequest>
{
    public UpdateSessionStatusRequestValidator()
    {
        RuleFor(x => x)
            .Must(x => x.Status.HasValue || x.AdvanceToNextQuestion)
            .WithMessage("Provide either a target Status or set AdvanceToNextQuestion to true.");

        RuleFor(x => x.Status)
            .IsInEnum()
            .When(x => x.Status.HasValue)
            .WithMessage("Status must be a valid SessionStatus value.");

        RuleFor(x => x)
            .Must(x => !x.AdvanceToNextQuestion || x.Status is null or SessionStatus.Active)
            .WithMessage("AdvanceToNextQuestion cannot be combined with Waiting or Finished status.");
    }
}
