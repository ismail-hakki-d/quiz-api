using System.Text.RegularExpressions;
using FluentValidation;
using QuizPulse.Api.DTOs.Tags;

namespace QuizPulse.Api.Validators.Tags;

public sealed partial class CreateTagRequestValidator : AbstractValidator<CreateTagRequest>
{
    public const int MinLength = 2;
    public const int MaxLength = 64;

    public CreateTagRequestValidator()
    {
        RuleFor(x => x.Name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Tag name is required.")
            .Must(name => name.Trim().Length is >= MinLength and <= MaxLength)
            .WithMessage($"Tag name must be between {MinLength} and {MaxLength} characters long.")
            .Must(name => AllowedTagNameRegex().IsMatch(name.Trim()))
            .WithMessage("Tag name contains unsupported characters.");
    }

    [GeneratedRegex(@"^[\p{L}\p{N}.][\p{L}\p{N} +#._-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex AllowedTagNameRegex();
}
