using QuizPulse.Api.DTOs.Answers;

namespace QuizPulse.Api.Services.Answers;

public interface IAnswerService
{
    Task<SubmitAnswerResponse> SubmitAnswerAsync(
        Guid sessionId,
        Guid userId,
        SubmitAnswerRequest request,
        CancellationToken cancellationToken = default);
}
