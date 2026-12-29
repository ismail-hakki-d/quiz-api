using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuizPulse.Api.Authorization;
using QuizPulse.Api.DTOs.Leaderboard;
using QuizPulse.Api.Services.Leaderboard;

namespace QuizPulse.Api.Controllers;

/// <summary>
/// Exposes global rankings, per-session scoreboards, and authenticated player statistics.
/// </summary>
[ApiController]
[Route("api/leaderboard")]
[Produces("application/json")]
public sealed class LeaderboardController(
    ILeaderboardService leaderboardService) : ControllerBase
{
    /// <summary>
    /// Returns the public global leaderboard ranked by cumulative score across sessions.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("global")]
    [ProducesResponseType<GlobalLeaderboardResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<GlobalLeaderboardResponse>> GetGlobal(
        [FromQuery] int top = LeaderboardService.DefaultTopLimit,
        CancellationToken cancellationToken = default)
    {
        if (top is < 1 or > LeaderboardService.MaxTopLimit)
        {
            ModelState.AddModelError(
                nameof(top),
                $"The 'top' query parameter must be between 1 and {LeaderboardService.MaxTopLimit}.");

            return ValidationProblem(ModelState);
        }

        var leaderboard = await leaderboardService.GetGlobalLeaderboardAsync(top, cancellationToken);
        Response.Headers["X-Cache"] = leaderboard.FromCache ? "HIT" : "MISS";
        return Ok(leaderboard);
    }

    /// <summary>
    /// Returns the live or final scoreboard for a specific game session.
    /// </summary>
    [Authorize]
    [HttpGet("sessions/{sessionId:guid}")]
    [ProducesResponseType<SessionScoreboardResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SessionScoreboardResponse>> GetSessionScoreboard(
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        var scoreboard = await leaderboardService.GetSessionScoreboardAsync(sessionId, cancellationToken);
        return Ok(scoreboard);
    }

    /// <summary>
    /// Returns aggregated statistics and global rank for the currently authenticated player.
    /// </summary>
    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType<PlayerStatsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlayerStatsResponse>> GetMyStats(
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var stats = await leaderboardService.GetPlayerStatsAsync(userId, cancellationToken);
        return Ok(stats);
    }
}
