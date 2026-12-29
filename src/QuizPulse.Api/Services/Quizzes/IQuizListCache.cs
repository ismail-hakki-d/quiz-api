using QuizPulse.Api.DTOs.Common;
using QuizPulse.Api.DTOs.Quizzes;

namespace QuizPulse.Api.Services.Quizzes;

/// <summary>
/// Caches public published quiz listing responses and supports atomic versioned invalidation.
/// </summary>
public interface IQuizListCache
{
    Task<PagedResult<QuizSummaryResponse>> GetOrCreateAsync(
        QuizQueryParameters query,
        Func<CancellationToken, Task<PagedResult<QuizSummaryResponse>>> factory,
        CancellationToken cancellationToken = default);

    void Invalidate();
}
