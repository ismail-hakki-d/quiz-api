namespace QuizPulse.Api.Exceptions;

public sealed class NotFoundException(string message)
    : AppException(
        message,
        StatusCodes.Status404NotFound,
        "Not Found",
        "https://tools.ietf.org/html/rfc9110#section-15.5.5");
