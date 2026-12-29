using QuizPulse.Api.Entities.Enums;
using QuizPulse.Api.Exceptions;

namespace QuizPulse.Api.Services.Answers;

/// <summary>
/// Pure validation guards enforcing session state, active-question match, option bounds,
/// time-limit expiration (409), and duplicate submission protection (409).
/// </summary>
public static class AnswerSubmissionGuards
{
    public static void EnsureSessionActive(SessionStatus status, Guid sessionId)
    {
        if (status != SessionStatus.Active)
        {
            throw new ConflictException(
                $"Cannot submit an answer for session '{sessionId}' because its status is {status}.");
        }
    }

    public static void EnsureQuestionIsCurrent(
        Guid requestedQuestionId,
        Guid activeQuestionId,
        Guid sessionId)
    {
        if (requestedQuestionId != activeQuestionId)
        {
            throw new ConflictException(
                $"Question '{requestedQuestionId}' is not currently active in session '{sessionId}' (it may have expired or not started yet).");
        }
    }

    public static void EnsureOptionInRange(int selectedOptionIndex, int optionCount, Guid questionId)
    {
        if (optionCount <= 0 || selectedOptionIndex < 0 || selectedOptionIndex >= optionCount)
        {
            throw new BadRequestException(
                $"SelectedOptionIndex '{selectedOptionIndex}' is out of range for question '{questionId}' (valid range: 0..{Math.Max(0, optionCount - 1)}).");
        }
    }

    public static void EnsureWithinTimeLimit(int responseTimeMs, int timeLimitSeconds, Guid questionId)
    {
        var timeLimitMs = timeLimitSeconds * 1000L;
        if (responseTimeMs < 0)
        {
            throw new BadRequestException("ResponseTimeMs cannot be negative.");
        }

        if (responseTimeMs > timeLimitMs)
        {
            throw new ConflictException(
                $"Answer for question '{questionId}' expired ({responseTimeMs} ms exceeds the {timeLimitMs} ms limit).");
        }
    }

    public static void EnsureNotDuplicate(bool alreadyAnswered, Guid participantId, Guid questionId)
    {
        if (alreadyAnswered)
        {
            throw new ConflictException(
                $"Participant '{participantId}' has already submitted an answer for question '{questionId}'.");
        }
    }
}
