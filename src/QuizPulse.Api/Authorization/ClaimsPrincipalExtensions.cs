using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using QuizPulse.Api.Exceptions;

namespace QuizPulse.Api.Authorization;

public static class ClaimsPrincipalExtensions
{
    public static bool TryGetUserId(this ClaimsPrincipal principal, out Guid userId)
    {
        ArgumentNullException.ThrowIfNull(principal);

        var rawId = principal.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? principal.FindFirstValue(ClaimTypes.NameIdentifier);

        return Guid.TryParse(rawId, out userId);
    }

    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        if (!principal.TryGetUserId(out var userId))
        {
            throw new UnauthorizedException("Authentication is required to access this resource.");
        }

        return userId;
    }
}
