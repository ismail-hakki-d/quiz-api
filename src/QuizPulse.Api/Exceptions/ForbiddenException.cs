namespace QuizPulse.Api.Exceptions;

public sealed class ForbiddenException(string message)
    : AppException(
        message,
        StatusCodes.Status403Forbidden,
        "Forbidden",
        "https://tools.ietf.org/html/rfc9110#section-15.5.4");
