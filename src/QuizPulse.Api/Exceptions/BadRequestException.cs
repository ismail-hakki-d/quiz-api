namespace QuizPulse.Api.Exceptions;

public sealed class BadRequestException(string message)
    : AppException(
        message,
        StatusCodes.Status400BadRequest,
        "Bad Request",
        "https://tools.ietf.org/html/rfc9110#section-15.5.1");
