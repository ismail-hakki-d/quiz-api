using QuizPulse.Api.Entities;

namespace QuizPulse.Api.Services.Auth;

public sealed record JwtTokenResult(string AccessToken, DateTimeOffset ExpiresAt);

public interface IJwtTokenService
{
    JwtTokenResult GenerateToken(User user);
}
