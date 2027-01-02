using System.ComponentModel.DataAnnotations;
using QuizPulse.Api.Options;

namespace QuizPulse.Tests.Security;

public sealed class RateLimitingOptionsTests
{
    [Fact]
    public void Defaults_PassDataAnnotationsValidation()
    {
        var options = new RateLimitingOptions();
        var results = new List<ValidationResult>();

        var isValid = Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);

        Assert.True(isValid);
        Assert.Empty(results);
        Assert.Equal("auth", RateLimitingOptions.AuthPolicy);
        Assert.Equal("answers", RateLimitingOptions.AnswerPolicy);
    }

    [Theory]
    [InlineData(0, 60)]
    [InlineData(10, 0)]
    [InlineData(-5, 60)]
    public void InvalidAuthLimits_FailValidation(int permitLimit, int windowSeconds)
    {
        var options = new RateLimitingOptions
        {
            AuthPermitLimit = permitLimit,
            AuthWindowSeconds = windowSeconds
        };
        var results = new List<ValidationResult>();

        var isValid = Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);

        Assert.False(isValid);
        Assert.NotEmpty(results);
    }
}
