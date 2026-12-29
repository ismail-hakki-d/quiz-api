namespace QuizPulse.Api.Services.Answers;

public interface ISpeedScoringCalculator
{
    /// <summary>
    /// Computes speed-weighted points for a submitted answer in [0, basePoints].
    /// Correct answers earn between 50% (at deadline) and 100% (instant) of BasePoints.
    /// </summary>
    int CalculatePoints(int basePoints, int timeLimitSeconds, int responseTimeMs, bool isCorrect);

    /// <summary>
    /// Computes player accuracy as a percentage rounded to two decimal places.
    /// </summary>
    double CalculateAccuracyPercent(int correctCount, int answeredCount);
}
