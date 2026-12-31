using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using QuizPulse.Api.Authorization;
using QuizPulse.Api.Data;
using QuizPulse.Api.Entities.Enums;
using QuizPulse.Api.Services.Sessions;
using QuizPulse.Api.Validators.Sessions;

namespace QuizPulse.Api.Hubs;

/// <summary>
/// SignalR hub managing authenticated room groups for live QuizPulse game sessions.
/// </summary>
[Authorize]
public sealed class QuizHub(
    AppDbContext dbContext,
    IGameSessionService gameSessionService,
    ILogger<QuizHub> logger) : Hub<IQuizHubClient>
{
    public static string GetRoomGroupName(string joinCode) =>
        $"room:{GameSessionMapper.NormalizeJoinCode(joinCode)}";

    public override Task OnConnectedAsync()
    {
        var userId = Context.User?.TryGetUserId(out var parsedId) == true ? parsedId : (Guid?)null;
        logger.LogInformation(
            "SignalR client connected (ConnectionId: {ConnectionId}, UserId: {UserId}).",
            Context.ConnectionId,
            userId);

        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = Context.User?.TryGetUserId(out var parsedId) == true ? parsedId : (Guid?)null;
        if (exception is null)
        {
            logger.LogInformation(
                "SignalR client disconnected (ConnectionId: {ConnectionId}, UserId: {UserId}).",
                Context.ConnectionId,
                userId);
        }
        else
        {
            logger.LogWarning(
                exception,
                "SignalR client disconnected with error (ConnectionId: {ConnectionId}, UserId: {UserId}).",
                Context.ConnectionId,
                userId);
        }

        return base.OnDisconnectedAsync(exception);
    }

    public async Task JoinRoom(string joinCode)
    {
        var normalizedCode = ValidateAndNormalizeJoinCode(joinCode);
        var userId = Context.User?.GetUserId()
            ?? throw new HubException("Authentication is required to join a room.");

        var sessionAccess = await dbContext.GameSessions
            .AsNoTracking()
            .Where(s => s.JoinCode == normalizedCode)
            .Select(s => new
            {
                s.Id,
                s.HostId,
                IsParticipant = s.Participants.Any(p => p.UserId == userId)
            })
            .FirstOrDefaultAsync(Context.ConnectionAborted)
            ?? throw new HubException($"Game session with join code '{normalizedCode}' was not found.");

        var isAdmin = Context.User?.IsInRole(nameof(UserRole.Admin)) == true;
        if (!isAdmin && sessionAccess.HostId != userId && !sessionAccess.IsParticipant)
        {
            logger.LogWarning(
                "Denied SignalR JoinRoom for user {UserId} on session {SessionId} ({JoinCode}).",
                userId,
                sessionAccess.Id,
                normalizedCode);

            throw new HubException("You must join the session via POST /api/sessions/join or be its host to subscribe.");
        }

        var groupName = GetRoomGroupName(normalizedCode);
        await Groups.AddToGroupAsync(Context.ConnectionId, groupName, Context.ConnectionAborted);

        logger.LogInformation(
            "SignalR connection {ConnectionId} (user {UserId}) joined room {GroupName} (session {SessionId}).",
            Context.ConnectionId,
            userId,
            groupName,
            sessionAccess.Id);

        var snapshot = await gameSessionService.GetSessionByJoinCodeAsync(normalizedCode, Context.ConnectionAborted);
        await Clients.Caller.LobbyUpdated(snapshot);
    }

    public async Task LeaveRoom(string joinCode)
    {
        var normalizedCode = ValidateAndNormalizeJoinCode(joinCode);
        var groupName = GetRoomGroupName(normalizedCode);

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName, Context.ConnectionAborted);

        logger.LogInformation(
            "SignalR connection {ConnectionId} left room {GroupName}.",
            Context.ConnectionId,
            groupName);
    }

    private static string ValidateAndNormalizeJoinCode(string? joinCode)
    {
        if (string.IsNullOrWhiteSpace(joinCode))
        {
            throw new HubException("JoinCode is required.");
        }

        var normalized = GameSessionMapper.NormalizeJoinCode(joinCode);
        if (normalized.Length is < JoinSessionRequestValidator.MinLength or > JoinSessionRequestValidator.MaxLength ||
            !normalized.All(char.IsAsciiLetterOrDigit))
        {
            throw new HubException(
                $"JoinCode must be between {JoinSessionRequestValidator.MinLength} and {JoinSessionRequestValidator.MaxLength} ASCII alphanumeric characters.");
        }

        return normalized;
    }
}
