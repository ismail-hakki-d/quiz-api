using QuizPulse.Api.Entities.Enums;
using QuizPulse.Api.Exceptions;
using QuizPulse.Api.Services.Sessions;

namespace QuizPulse.Tests.Sessions;

public sealed class SessionStateMachineTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 31, 17, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ApplyTransition_WaitingToActive_StartsAtFirstQuestion()
    {
        var result = SessionStateMachine.ApplyTransition(
            currentStatus: SessionStatus.Waiting,
            currentQuestionIdx: -1,
            totalQuestions: 3,
            currentStartedAt: null,
            currentEndedAt: null,
            targetStatus: SessionStatus.Active,
            advanceToNextQuestion: false,
            utcNow: Now);

        Assert.Equal(SessionStatus.Active, result.Status);
        Assert.Equal(0, result.CurrentQuestionIdx);
        Assert.Equal(Now, result.StartedAt);
        Assert.Null(result.EndedAt);
    }

    [Fact]
    public void ApplyTransition_ActiveAdvance_IncrementsQuestionIndex()
    {
        var result = SessionStateMachine.ApplyTransition(
            currentStatus: SessionStatus.Active,
            currentQuestionIdx: 0,
            totalQuestions: 3,
            currentStartedAt: Now,
            currentEndedAt: null,
            targetStatus: null,
            advanceToNextQuestion: true,
            utcNow: Now.AddSeconds(20));

        Assert.Equal(SessionStatus.Active, result.Status);
        Assert.Equal(1, result.CurrentQuestionIdx);
        Assert.Equal(Now, result.StartedAt);
        Assert.Null(result.EndedAt);
    }

    [Fact]
    public void ApplyTransition_ActiveToFinished_SetsEndedAt()
    {
        var endedAt = Now.AddMinutes(3);
        var result = SessionStateMachine.ApplyTransition(
            currentStatus: SessionStatus.Active,
            currentQuestionIdx: 2,
            totalQuestions: 3,
            currentStartedAt: Now,
            currentEndedAt: null,
            targetStatus: SessionStatus.Finished,
            advanceToNextQuestion: false,
            utcNow: endedAt);

        Assert.Equal(SessionStatus.Finished, result.Status);
        Assert.Equal(2, result.CurrentQuestionIdx);
        Assert.Equal(endedAt, result.EndedAt);
    }

    [Fact]
    public void ApplyTransition_WaitingToFinished_ThrowsConflict()
    {
        Assert.Throws<ConflictException>(() =>
            SessionStateMachine.ApplyTransition(
                SessionStatus.Waiting, -1, 3, null, null, SessionStatus.Finished, false, Now));
    }

    [Fact]
    public void ApplyTransition_WaitingAdvanceWithoutActive_ThrowsConflict()
    {
        Assert.Throws<ConflictException>(() =>
            SessionStateMachine.ApplyTransition(
                SessionStatus.Waiting, -1, 3, null, null, null, true, Now));
    }

    [Fact]
    public void ApplyTransition_ActiveToWaiting_ThrowsConflict()
    {
        Assert.Throws<ConflictException>(() =>
            SessionStateMachine.ApplyTransition(
                SessionStatus.Active, 0, 3, Now, null, SessionStatus.Waiting, false, Now));
    }

    [Fact]
    public void ApplyTransition_ActiveWithoutAdvance_ThrowsConflict()
    {
        Assert.Throws<ConflictException>(() =>
            SessionStateMachine.ApplyTransition(
                SessionStatus.Active, 0, 3, Now, null, SessionStatus.Active, false, Now));
    }

    [Fact]
    public void ApplyTransition_AdvancePastLastQuestion_ThrowsConflict()
    {
        Assert.Throws<ConflictException>(() =>
            SessionStateMachine.ApplyTransition(
                SessionStatus.Active, 2, 3, Now, null, null, true, Now));
    }

    [Fact]
    public void ApplyTransition_FromFinished_ThrowsConflict()
    {
        Assert.Throws<ConflictException>(() =>
            SessionStateMachine.ApplyTransition(
                SessionStatus.Finished, 2, 3, Now, Now.AddMinutes(2), SessionStatus.Active, true, Now.AddMinutes(3)));
    }

    [Fact]
    public void ApplyTransition_FinishedCombinedWithAdvance_ThrowsBadRequest()
    {
        Assert.Throws<BadRequestException>(() =>
            SessionStateMachine.ApplyTransition(
                SessionStatus.Active, 1, 3, Now, null, SessionStatus.Finished, true, Now));
    }

    [Fact]
    public void ApplyTransition_NoActionProvided_ThrowsBadRequest()
    {
        Assert.Throws<BadRequestException>(() =>
            SessionStateMachine.ApplyTransition(
                SessionStatus.Waiting, -1, 3, null, null, null, false, Now));
    }

    [Fact]
    public void ApplyTransition_StartingEmptyQuiz_ThrowsBadRequest()
    {
        Assert.Throws<BadRequestException>(() =>
            SessionStateMachine.ApplyTransition(
                SessionStatus.Waiting, -1, 0, null, null, SessionStatus.Active, false, Now));
    }
}
