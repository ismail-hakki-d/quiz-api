using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using QuizPulse.Api.Authorization;
using QuizPulse.Api.DTOs.Answers;
using QuizPulse.Api.DTOs.Sessions;
using QuizPulse.Api.Options;
using QuizPulse.Api.Services.Answers;
using QuizPulse.Api.Services.Sessions;
using QuizPulse.Api.Validators.Sessions;

namespace QuizPulse.Api.Controllers;

/// <summary>
/// Manages live multiplayer quiz game sessions, player joins, host-driven state transitions, and answer submissions.
/// </summary>
[Authorize]
[ApiController]
[Route("api/sessions")]
[Produces("application/json")]
public sealed class SessionsController(
    IGameSessionService gameSessionService,
    IAnswerService answerService,
    IValidator<CreateGameSessionRequest> createValidator,
    IValidator<JoinSessionRequest> joinValidator,
    IValidator<UpdateSessionStatusRequest> updateStatusValidator,
    IValidator<SubmitAnswerRequest> submitAnswerValidator) : ControllerBase
{
    /// <summary>
    /// Creates a new waiting game session for a published quiz and generates a unique join code.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<GameSessionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GameSessionResponse>> CreateSession(
        [FromBody] CreateGameSessionRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(createValidator, request, cancellationToken);
        if (validationError is not null)
        {
            return validationError;
        }

        var hostId = User.GetUserId();
        var session = await gameSessionService.CreateSessionAsync(hostId, request, cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = session.Id }, session);
    }

    /// <summary>
    /// Gets the current state of a game session, including participants and the active question (without correct answers).
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<GameSessionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GameSessionResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var session = await gameSessionService.GetSessionByIdAsync(id, cancellationToken);
        return Ok(session);
    }

    /// <summary>
    /// Looks up a game session by its unique room join code.
    /// </summary>
    [HttpGet("code/{joinCode}")]
    [ProducesResponseType<GameSessionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GameSessionResponse>> GetByJoinCode(
        string joinCode,
        CancellationToken cancellationToken)
    {
        var trimmed = joinCode.Trim();
        if (trimmed.Length is < JoinSessionRequestValidator.MinLength or > JoinSessionRequestValidator.MaxLength ||
            !trimmed.All(char.IsAsciiLetterOrDigit))
        {
            ModelState.AddModelError(
                nameof(joinCode),
                $"JoinCode must be between {JoinSessionRequestValidator.MinLength} and {JoinSessionRequestValidator.MaxLength} ASCII alphanumeric characters.");

            return ValidationProblem(ModelState);
        }

        var session = await gameSessionService.GetSessionByJoinCodeAsync(trimmed, cancellationToken);
        return Ok(session);
    }

    /// <summary>
    /// Lists all participants in a session ordered by score descending and join time ascending.
    /// </summary>
    [HttpGet("{id:guid}/participants")]
    [ProducesResponseType<IReadOnlyList<SessionParticipantResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<SessionParticipantResponse>>> GetParticipants(
        Guid id,
        CancellationToken cancellationToken)
    {
        var participants = await gameSessionService.GetParticipantsAsync(id, cancellationToken);
        return Ok(participants);
    }

    /// <summary>
    /// Joins the authenticated player to a waiting game session using its room join code.
    /// </summary>
    [HttpPost("join")]
    [ProducesResponseType<SessionParticipantResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SessionParticipantResponse>> JoinSession(
        [FromBody] JoinSessionRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(joinValidator, request, cancellationToken);
        if (validationError is not null)
        {
            return validationError;
        }

        var userId = User.GetUserId();
        var participant = await gameSessionService.JoinSessionAsync(userId, request, cancellationToken);

        return StatusCode(StatusCodes.Status201Created, participant);
    }

    /// <summary>
    /// Advances a session through Waiting -&gt; Active -&gt; Finished or moves to the next question.
    /// Restricted to the session host or an Admin; supports optimistic concurrency via ExpectedRowVersion.
    /// </summary>
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType<GameSessionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GameSessionResponse>> UpdateStatus(
        Guid id,
        [FromBody] UpdateSessionStatusRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(updateStatusValidator, request, cancellationToken);
        if (validationError is not null)
        {
            return validationError;
        }

        var actorId = User.GetUserId();
        var session = await gameSessionService.UpdateSessionStatusAsync(id, actorId, request, cancellationToken);

        return Ok(session);
    }

    /// <summary>
    /// Submits an answer for the active question in a game session and updates the player's score and accuracy transactionally.
    /// </summary>
    [HttpPost("{id:guid}/answers")]
    [EnableRateLimiting(RateLimitingOptions.AnswerPolicy)]
    [ProducesResponseType<SubmitAnswerResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<SubmitAnswerResponse>> SubmitAnswer(
        Guid id,
        [FromBody] SubmitAnswerRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(submitAnswerValidator, request, cancellationToken);
        if (validationError is not null)
        {
            return validationError;
        }

        var userId = User.GetUserId();
        var result = await answerService.SubmitAnswerAsync(id, userId, request, cancellationToken);

        return StatusCode(StatusCodes.Status201Created, result);
    }

    private async Task<ActionResult?> ValidateRequestAsync<T>(
        IValidator<T> validator,
        T request,
        CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(request, cancellationToken);
        if (result.IsValid)
        {
            return null;
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(error.PropertyName, error.ErrorMessage);
        }

        return ValidationProblem(ModelState);
    }
}
