namespace QuizPulse.Api.Exceptions;

public sealed class ConflictException(string message)
    : AppException(
        message,
        StatusCodes.Status409Conflict,
        "Conflict",
        "https://tools.ietf.org/html/rfc9110#section-15.5.10");
