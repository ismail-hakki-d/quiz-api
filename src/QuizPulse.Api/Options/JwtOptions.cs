using System.ComponentModel.DataAnnotations;

namespace QuizPulse.Api.Options;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; init; } = "QuizPulse.Api";

    [Required]
    public string Audience { get; init; } = "QuizPulse.Client";

    [Required]
    [MinLength(32, ErrorMessage = "Jwt:SigningKey must be at least 32 characters long.")]
    public string SigningKey { get; init; } = string.Empty;

    [Range(5, 1440)]
    public int ExpiryMinutes { get; init; } = 60;
}
