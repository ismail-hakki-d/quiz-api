namespace QuizPulse.Api.Exceptions;

public abstract class AppException(
    string message,
    int statusCode,
    string title,
    string typeUri) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Title { get; } = title;
    public string TypeUri { get; } = typeUri;
}
