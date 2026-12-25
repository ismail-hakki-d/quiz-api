using FluentValidation;
using QuizPulse.Api.DTOs.Sessions;

namespace QuizPulse.Api.Validators.Sessions;

public sealed class JoinSessionRequestValidator : AbstractValidator<JoinSessionRequest>
{
    public const int MinLength = 6;
    public const int MaxLength = 12;

    public JoinSessionRequestValidator()
    {
        RuleFor(x => x.JoinCode)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("JoinCode is required.")
            .Must(code => code.Trim().Length is >= MinLength and <= MaxLength)
            .WithMessage($"JoinCode must be between {MinLength} and {MaxLength} characters.")
            .Must(code => code.Trim().All(char.IsAsciiLetterOrDigit))
            .WithMessage("JoinCode must contain only ASCII letters and digits.");
    }
}
