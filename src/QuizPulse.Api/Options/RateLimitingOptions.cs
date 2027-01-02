using System.ComponentModel.DataAnnotations;

namespace QuizPulse.Api.Options;

/// <summary>
/// Strongly-typed configuration for ASP.NET Core built-in rate limiting policies.
/// </summary>
public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public const string AuthPolicy = "auth";
    public const string AnswerPolicy = "answers";

    [Range(1, 1000)]
    public int AuthPermitLimit { get; init; } = 10;

    [Range(1, 3600)]
    public int AuthWindowSeconds { get; init; } = 60;

    [Range(1, 1000)]
    public int AnswerPermitLimit { get; init; } = 30;

    [Range(1, 3600)]
    public int AnswerWindowSeconds { get; init; } = 60;

    [Range(1, 10000)]
    public int GlobalPermitLimit { get; init; } = 120;

    [Range(1, 3600)]
    public int GlobalWindowSeconds { get; init; } = 60;
}
