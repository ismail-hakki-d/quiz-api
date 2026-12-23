namespace QuizPulse.Api.Exceptions;

public sealed class UnauthorizedException(string message)
    : AppException(
        message,
        StatusCodes.Status401Unauthorized,
        "Unauthorized",
        "https://tools.ietf.org/html/rfc9110#section-15.5.2");
