namespace QuizPulse.Api.Options;

public sealed class CorsOptions
{
    public const string SectionName = "Cors";
    public const string PolicyName = "QuizPulseCors";

    public string[] AllowedOrigins { get; init; } = [];
}
