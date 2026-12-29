using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuizPulse.Api.Authorization;
using QuizPulse.Api.DTOs.Common;
using QuizPulse.Api.DTOs.Quizzes;
using QuizPulse.Api.Entities.Enums;
using QuizPulse.Api.Services.Quizzes;

namespace QuizPulse.Api.Controllers;

/// <summary>
/// Manages quiz creation, discovery, updates, and deletion with role and ownership enforcement.
/// </summary>
[ApiController]
[Route("api/quizzes")]
[Produces("application/json")]
public sealed class QuizzesController(
    IQuizService quizService,
    IValidator<QuizQueryParameters> queryValidator,
    IValidator<CreateQuizRequest> createValidator,
    IValidator<UpdateQuizRequest> updateValidator) : ControllerBase
{
    /// <summary>
    /// Searches, filters, sorts, and paginates quizzes. Anonymous callers only see published quizzes.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<PagedResult<QuizSummaryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<QuizSummaryResponse>>> GetAll(
        [FromQuery] QuizQueryParameters query,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(queryValidator, query, cancellationToken);
        if (validationError is not null)
        {
            return validationError;
        }

        Guid? currentUserId = User.TryGetUserId(out var userId) ? userId : null;
        var isAdmin = User.IsInRole(nameof(UserRole.Admin));

        var result = await quizService.GetQuizzesAsync(query, currentUserId, isAdmin, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Returns details for a single quiz. Draft quizzes are visible only to their owner or an Admin.
    /// </summary>
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType<QuizResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<QuizResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        Guid? currentUserId = User.TryGetUserId(out var userId) ? userId : null;
        var isAdmin = User.IsInRole(nameof(UserRole.Admin));

        var quiz = await quizService.GetQuizByIdAsync(id, currentUserId, isAdmin, cancellationToken);
        return Ok(quiz);
    }

    /// <summary>
    /// Creates a new draft quiz with optional tag associations. Restricted to Creator and Admin accounts.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.CreatorOrAdmin)]
    [ProducesResponseType<QuizResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<QuizResponse>> Create(
        [FromBody] CreateQuizRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(createValidator, request, cancellationToken);
        if (validationError is not null)
        {
            return validationError;
        }

        var creatorId = User.GetUserId();
        var quiz = await quizService.CreateQuizAsync(creatorId, request, cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = quiz.Id }, quiz);
    }

    /// <summary>
    /// Updates quiz metadata and tag associations. Allowed only for the quiz owner or an Admin.
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.CreatorOrAdmin)]
    [ProducesResponseType<QuizResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<QuizResponse>> Update(
        Guid id,
        [FromBody] UpdateQuizRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(updateValidator, request, cancellationToken);
        if (validationError is not null)
        {
            return validationError;
        }

        var actorId = User.GetUserId();
        var isAdmin = User.IsInRole(nameof(UserRole.Admin));

        var quiz = await quizService.UpdateQuizAsync(id, actorId, isAdmin, request, cancellationToken);
        return Ok(quiz);
    }

    /// <summary>
    /// Publishes or unpublishes a quiz. Publishing requires at least one question and invalidates the public list cache.
    /// </summary>
    [HttpPatch("{id:guid}/publish")]
    [Authorize(Policy = AuthorizationPolicies.CreatorOrAdmin)]
    [ProducesResponseType<QuizResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<QuizResponse>> SetPublishStatus(
        Guid id,
        [FromBody] PublishQuizRequest request,
        CancellationToken cancellationToken)
    {
        var actorId = User.GetUserId();
        var isAdmin = User.IsInRole(nameof(UserRole.Admin));

        var quiz = await quizService.SetPublishStatusAsync(id, actorId, isAdmin, request, cancellationToken);
        return Ok(quiz);
    }

    /// <summary>
    /// Deletes a quiz that has no existing game sessions. Allowed only for the quiz owner or an Admin.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.CreatorOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var actorId = User.GetUserId();
        var isAdmin = User.IsInRole(nameof(UserRole.Admin));

        await quizService.DeleteQuizAsync(id, actorId, isAdmin, cancellationToken);
        return NoContent();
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
