using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace QuizPulse.Api.OpenApi;

/// <summary>
/// Configures OpenAPI document metadata and attaches the JWT Bearer security scheme to authorized endpoints.
/// </summary>
public sealed class BearerSecuritySchemeTransformer : IOpenApiDocumentTransformer, IOpenApiOperationTransformer
{
    /// <summary>
    /// Security scheme identifier used across OpenAPI and Scalar configuration.
    /// </summary>
    public const string SchemeName = "Bearer";

    /// <summary>
    /// Populates API document info and registers the Bearer JWT security scheme definition.
    /// </summary>
    public Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        document.Info.Title = "QuizPulse API";
        document.Info.Version = "v1";
        document.Info.Description = "Real-time multiplayer quiz and competition REST API built with ASP.NET Core 10 and EF Core 10.";

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();

        document.Components.SecuritySchemes[SchemeName] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Enter your JWT access token without the 'Bearer ' prefix."
        };

        return Task.CompletedTask;
    }

    /// <summary>
    /// Adds the Bearer security requirement to operations protected by <see cref="IAuthorizeData"/> without <see cref="IAllowAnonymous"/>.
    /// </summary>
    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        var hasAuthorize = metadata.OfType<IAuthorizeData>().Any();
        var allowsAnonymous = metadata.OfType<IAllowAnonymous>().Any();

        if (hasAuthorize && !allowsAnonymous)
        {
            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(SchemeName, context.Document)] = []
            });
        }

        return Task.CompletedTask;
    }
}
