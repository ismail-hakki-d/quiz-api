namespace QuizPulse.Api.Options;

/// <summary>
/// Controls deployment-time operational flags such as public OpenAPI exposure and startup migrations.
/// </summary>
public sealed class DeploymentOptions
{
    public const string SectionName = "Deployment";

    /// <summary>
    /// Enables OpenAPI JSON and Scalar API Reference UI outside Development (e.g., live Render deployment).
    /// </summary>
    public bool OpenApiEnabled { get; init; } = true;

    /// <summary>
    /// Applies pending EF Core migrations automatically on startup when enabled via environment variables.
    /// </summary>
    public bool AutoMigrate { get; init; }
}
