using QuizPulse.Api.Services.Answers;

namespace QuizPulse.Tests.Sessions;

public sealed class SpeedScoringCalculatorTests
{
    private readonly SpeedScoringCalculator _calculator = new();

    [Theory]
    [InlineData(1000, 20, 0, true, 1000)]
    [InlineData(1000, 20, 10_000, true, 750)]
    [InlineData(1000, 20, 20_000, true, 500)]
    [InlineData(1200, 30, 15_000, true, 900)]
    [InlineData(1000, 20, 0, false, 0)]
    [InlineData(1000, 20, 5_000, false, 0)]
    [InlineData(0, 20, 1_000, true, 0)]
    [InlineData(1000, 0, 1_000, true, 0)]
    public void CalculatePoints_ReturnsExpectedSpeedWeightedScore(
        int basePoints,
        int timeLimitSeconds,
        int responseTimeMs,
        bool isCorrect,
        int expected)
    {
        var result = _calculator.CalculatePoints(basePoints, timeLimitSeconds, responseTimeMs, isCorrect);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void CalculatePoints_ClampsOutOfBoundsResponseTimeWithinRange()
    {
        var instant = _calculator.CalculatePoints(1000, 20, -500, true);
        var deadline = _calculator.CalculatePoints(1000, 20, 25_000, true);

        Assert.Equal(1000, instant);
        Assert.Equal(500, deadline);
    }

    [Theory]
    [InlineData(0, 0, 0.0)]
    [InlineData(0, 5, 0.0)]
    [InlineData(2, 3, 66.67)]
    [InlineData(3, 4, 75.0)]
    [InlineData(5, 5, 100.0)]
    public void CalculateAccuracyPercent_RoundsToTwoDecimalPlaces(
        int correctCount,
        int answeredCount,
        double expected)
    {
        var result = _calculator.CalculateAccuracyPercent(correctCount, answeredCount);
        Assert.Equal(expected, result);
    }
}
