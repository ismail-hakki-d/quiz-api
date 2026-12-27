namespace QuizPulse.Api.Authorization;

public static class AuthorizationPolicies
{
    public const string AdminOnly = "AdminOnly";
    public const string CreatorOrAdmin = "CreatorOrAdmin";
    public const string AdminOrOwner = "AdminOrOwner";
}
