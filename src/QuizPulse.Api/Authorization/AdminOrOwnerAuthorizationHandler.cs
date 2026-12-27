using Microsoft.AspNetCore.Authorization;
using QuizPulse.Api.Entities.Enums;

namespace QuizPulse.Api.Authorization;

public sealed class AdminOrOwnerAuthorizationHandler
    : AuthorizationHandler<OwnerOrAdminRequirement, Guid>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        OwnerOrAdminRequirement requirement,
        Guid ownerId)
    {
        if (context.User.IsInRole(nameof(UserRole.Admin)))
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        if (context.User.TryGetUserId(out var currentUserId) && currentUserId == ownerId)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
