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
}
