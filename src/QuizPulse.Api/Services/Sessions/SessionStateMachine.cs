using QuizPulse.Api.Entities.Enums;
using QuizPulse.Api.Exceptions;

namespace QuizPulse.Api.Services.Sessions;

public sealed record SessionTransitionResult(
    SessionStatus Status,
    int CurrentQuestionIdx,
    DateTimeOffset? StartedAt,
    DateTimeOffset? EndedAt);

/// <summary>
/// Pure state machine governing valid GameSession lifecycle transitions:
/// Waiting -&gt; Active (index 0) -&gt; next question (index + 1) -&gt; Finished.
/// </summary>
public static class SessionStateMachine
{
    public static SessionTransitionResult ApplyTransition(
        SessionStatus currentStatus,
        int currentQuestionIdx,
        int totalQuestions,
        DateTimeOffset? currentStartedAt,
        DateTimeOffset? currentEndedAt,
        SessionStatus? targetStatus,
        bool advanceToNextQuestion,
        DateTimeOffset utcNow)
    {
        if (currentStatus == SessionStatus.Finished)
        {
            throw new ConflictException(
                "Session has already finished and cannot transition to another state or advance questions.");
        }

        if (targetStatus is null && !advanceToNextQuestion)
        {
            throw new BadRequestException(
                "Provide either a target Status or set AdvanceToNextQuestion to true.");
        }

        if (targetStatus == SessionStatus.Waiting)
        {
            throw new ConflictException(
                $"Cannot transition session from {currentStatus} to {SessionStatus.Waiting}.");
        }

        if (targetStatus == SessionStatus.Finished)
        {
            if (advanceToNextQuestion)
            {
                throw new BadRequestException(
                    "AdvanceToNextQuestion cannot be combined with Finished status.");
            }

            if (currentStatus != SessionStatus.Active)
            {
                throw new ConflictException(
                    $"Cannot finish a session while it is {currentStatus}. Start the session first.");
            }

            return new SessionTransitionResult(
                Status: SessionStatus.Finished,
                CurrentQuestionIdx: currentQuestionIdx,
                StartedAt: currentStartedAt,
                EndedAt: currentEndedAt ?? utcNow);
        }

        if (currentStatus == SessionStatus.Waiting)
        {
            if (targetStatus != SessionStatus.Active)
            {
                throw new ConflictException(
                    "Session must be started (transition to Active) before advancing questions.");
            }

            if (totalQuestions <= 0)
            {
                throw new BadRequestException(
                    "Cannot start a game session for a quiz with no questions.");
            }

            return new SessionTransitionResult(
                Status: SessionStatus.Active,
                CurrentQuestionIdx: 0,
                StartedAt: currentStartedAt ?? utcNow,
                EndedAt: null);
        }

        // Current status is Active.
        if (!advanceToNextQuestion)
        {
            throw new ConflictException(
                "Session is already Active. Set AdvanceToNextQuestion to true to move to the next question, or set Status to Finished.");
        }

        var nextIndex = currentQuestionIdx + 1;
        if (nextIndex >= totalQuestions)
        {
            throw new ConflictException(
                "There are no more questions remaining. Set Status to Finished to end the session.");
        }

        return new SessionTransitionResult(
            Status: SessionStatus.Active,
            CurrentQuestionIdx: nextIndex,
            StartedAt: currentStartedAt,
            EndedAt: null);
    }
}
