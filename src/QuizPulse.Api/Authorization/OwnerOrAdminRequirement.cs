using Microsoft.AspNetCore.Authorization;

namespace QuizPulse.Api.Authorization;

public sealed class OwnerOrAdminRequirement : IAuthorizationRequirement;
