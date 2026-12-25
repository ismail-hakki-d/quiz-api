namespace QuizPulse.Api.Options;

public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    public bool Enabled { get; init; }

    public string? DefaultPassword { get; init; }
}
