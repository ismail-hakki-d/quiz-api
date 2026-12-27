using FluentValidation;
using QuizPulse.Api.DTOs.Sessions;

namespace QuizPulse.Api.Validators.Sessions;

public sealed class CreateGameSessionRequestValidator : AbstractValidator<CreateGameSessionRequest>
{
    public CreateGameSessionRequestValidator()
    {
        RuleFor(x => x.QuizId)
            .NotEmpty()
            .WithMessage("A valid QuizId is required to create a game session.");
    }
}
