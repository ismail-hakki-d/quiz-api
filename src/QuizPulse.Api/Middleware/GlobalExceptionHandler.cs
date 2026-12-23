using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using QuizPulse.Api.Exceptions;

namespace QuizPulse.Api.Middleware;

public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger,
    IHostEnvironment environment) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title, typeUri, detail) = MapException(exception);

        // Log only safe structured metadata; never log Authorization headers, tokens, or request bodies.
        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(
                exception,
                "Unhandled exception for {Method} {Path} returning {StatusCode} (TraceId: {TraceId})",
                httpContext.Request.Method,
                httpContext.Request.Path.Value,
                statusCode,
                httpContext.TraceIdentifier);
        }
        else
        {
            logger.LogWarning(
                "Request error for {Method} {Path} returning {StatusCode}: {ErrorTitle} (TraceId: {TraceId})",
                httpContext.Request.Method,
                httpContext.Request.Path.Value,
                statusCode,
                title,
                httpContext.TraceIdentifier);
        }

        httpContext.Response.StatusCode = statusCode;

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Type = typeUri,
            Detail = detail,
            Instance = httpContext.Request.Path.Value
        };

        problemDetails.Extensions["traceId"] = httpContext.TraceIdentifier;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problemDetails
        });
    }

    private (int StatusCode, string Title, string TypeUri, string Detail) MapException(Exception exception)
    {
        return exception switch
        {
            AppException appEx => (
                appEx.StatusCode,
                appEx.Title,
                appEx.TypeUri,
                appEx.Message),

            ArgumentException argEx => (
                StatusCodes.Status400BadRequest,
                "Bad Request",
                "https://tools.ietf.org/html/rfc9110#section-15.5.1",
                argEx.Message),

            UnauthorizedAccessException => (
                StatusCodes.Status401Unauthorized,
                "Unauthorized",
                "https://tools.ietf.org/html/rfc9110#section-15.5.2",
                "Authentication is required to access this resource."),

            KeyNotFoundException notFoundEx => (
                StatusCodes.Status404NotFound,
                "Not Found",
                "https://tools.ietf.org/html/rfc9110#section-15.5.5",
                notFoundEx.Message),

            _ => (
                StatusCodes.Status500InternalServerError,
                "Internal Server Error",
                "https://tools.ietf.org/html/rfc9110#section-15.6.1",
                environment.IsDevelopment()
                    ? exception.Message
                    : "An unexpected error occurred while processing your request.")
        };
    }
}
