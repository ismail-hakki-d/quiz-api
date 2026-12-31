using QuizPulse.Api.DTOs.Questions;

namespace QuizPulse.Api.Services.Questions;

/// <summary>
/// Manages quiz questions, answer visibility, ownership enforcement, and gap-free ordering.
/// </summary>
public interface IQuestionService
{
    Task<IReadOnlyList<QuestionResponse>> GetQuestionsAsync(
        Guid quizId,
        Guid? currentUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<QuestionResponse> GetQuestionByIdAsync(
        Guid quizId,
        Guid questionId,
        Guid? currentUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<QuestionResponse> CreateQuestionAsync(
        Guid quizId,
        Guid actorId,
        bool isAdmin,
        CreateQuestionRequest request,
        CancellationToken cancellationToken = default);

    Task<QuestionResponse> UpdateQuestionAsync(
        Guid quizId,
        Guid questionId,
        Guid actorId,
        bool isAdmin,
        UpdateQuestionRequest request,
        CancellationToken cancellationToken = default);

    Task DeleteQuestionAsync(
        Guid quizId,
        Guid questionId,
        Guid actorId,
        bool isAdmin,
        CancellationToken cancellationToken = default);
}
