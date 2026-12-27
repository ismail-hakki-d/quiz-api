namespace QuizPulse.Api.Services.Answers;

public sealed class SpeedScoringCalculator : ISpeedScoringCalculator
{
    public const double MinimumCorrectMultiplier = 0.5;
    public const double SpeedBonusMultiplier = 0.5;

    public int CalculatePoints(int basePoints, int timeLimitSeconds, int responseTimeMs, bool isCorrect)
    {
        if (!isCorrect || basePoints <= 0 || timeLimitSeconds <= 0)
        {
            return 0;
        }

        var timeLimitMs = timeLimitSeconds * 1000L;
        var clampedResponseMs = Math.Clamp(responseTimeMs, 0L, timeLimitMs);
        var timeRemainingRatio = 1.0 - ((double)clampedResponseMs / timeLimitMs);
        var speedFactor = MinimumCorrectMultiplier + (SpeedBonusMultiplier * timeRemainingRatio);

        return (int)Math.Round(basePoints * speedFactor, MidpointRounding.AwayFromZero);
    }

    public double CalculateAccuracyPercent(int correctCount, int answeredCount)
    {
        if (answeredCount <= 0 || correctCount <= 0)
        {
            return 0.0;
        }

        var ratio = Math.Clamp((double)correctCount / answeredCount, 0.0, 1.0);
        return Math.Round(ratio * 100.0, 2, MidpointRounding.AwayFromZero);
    }
}
