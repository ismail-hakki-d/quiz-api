using QuizPulse.Api.Entities.Enums;
using QuizPulse.Api.Exceptions;
using QuizPulse.Api.Services.Answers;

namespace QuizPulse.Tests.Sessions;

public sealed class AnswerSubmissionGuardsTests
{
    private static readonly Guid SessionId = Guid.NewGuid();
    private static readonly Guid ParticipantId = Guid.NewGuid();
    private static readonly Guid QuestionId = Guid.NewGuid();

    [Fact]
    public void EnsureSessionActive_AllowsActiveAndRejectsOthersWithConflict()
    {
        AnswerSubmissionGuards.EnsureSessionActive(SessionStatus.Active, SessionId);

        Assert.Throws<ConflictException>(() =>
            AnswerSubmissionGuards.EnsureSessionActive(SessionStatus.Waiting, SessionId));
        Assert.Throws<ConflictException>(() =>
            AnswerSubmissionGuards.EnsureSessionActive(SessionStatus.Finished, SessionId));
    }

    [Fact]
    public void EnsureQuestionIsCurrent_RejectsDifferentQuestionWithConflict()
    {
        AnswerSubmissionGuards.EnsureQuestionIsCurrent(QuestionId, QuestionId, SessionId);

        Assert.Throws<ConflictException>(() =>
            AnswerSubmissionGuards.EnsureQuestionIsCurrent(Guid.NewGuid(), QuestionId, SessionId));
    }

    [Theory]
    [InlineData(-1, 4)]
    [InlineData(4, 4)]
    [InlineData(0, 0)]
    public void EnsureOptionInRange_RejectsInvalidIndexWithBadRequest(int selected, int count)
    {
        Assert.Throws<BadRequestException>(() =>
            AnswerSubmissionGuards.EnsureOptionInRange(selected, count, QuestionId));
    }

    [Fact]
    public void EnsureWithinTimeLimit_EnforcesBoundsAndExpiredConflict()
    {
        AnswerSubmissionGuards.EnsureWithinTimeLimit(0, 20, QuestionId);
        AnswerSubmissionGuards.EnsureWithinTimeLimit(20_000, 20, QuestionId);

        Assert.Throws<BadRequestException>(() =>
            AnswerSubmissionGuards.EnsureWithinTimeLimit(-1, 20, QuestionId));
        Assert.Throws<ConflictException>(() =>
            AnswerSubmissionGuards.EnsureWithinTimeLimit(20_001, 20, QuestionId));
    }

    [Fact]
    public void EnsureNotDuplicate_RejectsAlreadyAnsweredWithConflict()
    {
        AnswerSubmissionGuards.EnsureNotDuplicate(false, ParticipantId, QuestionId);

        Assert.Throws<ConflictException>(() =>
            AnswerSubmissionGuards.EnsureNotDuplicate(true, ParticipantId, QuestionId));
    }
}
