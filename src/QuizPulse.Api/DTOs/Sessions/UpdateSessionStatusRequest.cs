using QuizPulse.Api.Entities.Enums;

namespace QuizPulse.Api.DTOs.Sessions;

public sealed record UpdateSessionStatusRequest(
    SessionStatus? Status = null,
    bool AdvanceToNextQuestion = false,
    uint? ExpectedRowVersion = null);
