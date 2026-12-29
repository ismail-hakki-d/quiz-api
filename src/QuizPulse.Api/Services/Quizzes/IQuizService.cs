using QuizPulse.Api.DTOs.Common;
using QuizPulse.Api.DTOs.Quizzes;

namespace QuizPulse.Api.Services.Quizzes;

public interface IQuizService
{
    Task<PagedResult<QuizSummaryResponse>> GetQuizzesAsync(
        QuizQueryParameters query,
        Guid? currentUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<QuizResponse> GetQuizByIdAsync(
        Guid id,
        Guid? currentUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<QuizResponse> CreateQuizAsync(
        Guid creatorId,
        CreateQuizRequest request,
        CancellationToken cancellationToken = default);

    Task<QuizResponse> UpdateQuizAsync(
        Guid id,
        Guid actorId,
        bool isAdmin,
        UpdateQuizRequest request,
        CancellationToken cancellationToken = default);

    Task<QuizResponse> SetPublishStatusAsync(
        Guid id,
        Guid actorId,
        bool isAdmin,
        PublishQuizRequest request,
        CancellationToken cancellationToken = default);

    Task DeleteQuizAsync(
        Guid id,
        Guid actorId,
        bool isAdmin,
        CancellationToken cancellationToken = default);
}
