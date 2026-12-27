using FluentValidation;
using QuizPulse.Api.DTOs.Auth;
using QuizPulse.Api.Entities.Enums;

namespace QuizPulse.Api.Validators.Auth;

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Username)
            .NotEmpty().WithMessage("Username is required.")
            .Length(3, 50).WithMessage("Username must be between 3 and 50 characters long.")
            .Matches("^[a-zA-Z0-9_.-]+$")
            .WithMessage("Username may only contain letters, digits, underscores, dots, and hyphens.");

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email address is required.")
            .MaximumLength(255).WithMessage("Email address must not exceed 255 characters.")
            .EmailAddress().WithMessage("A valid email address is required.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.")
            .MinimumLength(8).WithMessage("Password must be at least 8 characters long.")
            .MaximumLength(128).WithMessage("Password must not exceed 128 characters.")
            .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
            .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit.")
            .Matches("[^a-zA-Z0-9]").WithMessage("Password must contain at least one special character.");

        RuleFor(x => x.Role)
            .Must(BeAllowedSelfRegistrationRole)
            .When(x => !string.IsNullOrWhiteSpace(x.Role))
            .WithMessage($"Role must be either '{nameof(UserRole.Player)}' or '{nameof(UserRole.Creator)}'.");
    }

    private static bool BeAllowedSelfRegistrationRole(string? role)
    {
        return string.Equals(role?.Trim(), nameof(UserRole.Player), StringComparison.OrdinalIgnoreCase)
            || string.Equals(role?.Trim(), nameof(UserRole.Creator), StringComparison.OrdinalIgnoreCase);
    }
}
