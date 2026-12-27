using QuizPulse.Api.DTOs.Sessions;

namespace QuizPulse.Api.Services.Sessions;

public interface IGameSessionService
{
    Task<GameSessionResponse> CreateSessionAsync(
        Guid hostId,
        CreateGameSessionRequest request,
        CancellationToken cancellationToken = default);

    Task<GameSessionResponse> GetSessionByIdAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default);

    Task<GameSessionResponse> GetSessionByJoinCodeAsync(
        string joinCode,
        CancellationToken cancellationToken = default);

    Task<SessionParticipantResponse> JoinSessionAsync(
        Guid userId,
        JoinSessionRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SessionParticipantResponse>> GetParticipantsAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default);

    Task<GameSessionResponse> UpdateSessionStatusAsync(
        Guid sessionId,
        Guid actorId,
        UpdateSessionStatusRequest request,
        CancellationToken cancellationToken = default);
}
