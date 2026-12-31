using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuizPulse.Api.Authorization;
using QuizPulse.Api.DTOs.Questions;
using QuizPulse.Api.Entities.Enums;
using QuizPulse.Api.Services.Questions;

namespace QuizPulse.Api.Controllers;

/// <summary>
/// Manages questions nested under a quiz, hiding correct answers from non-owners and non-Admin callers.
/// </summary>
[ApiController]
[Route("api/quizzes/{quizId:guid}/questions")]
[Produces("application/json")]
public sealed class QuestionsController(
    IQuestionService questionService,
    IValidator<CreateQuestionRequest> createValidator,
    IValidator<UpdateQuestionRequest> updateValidator) : ControllerBase
{
    /// <summary>
    /// Lists all questions for a quiz in order. Correct answers are returned only to the quiz owner or an Admin.
    /// </summary>
    /// <param name="quizId">Parent quiz identifier.</param>
    /// <param name="cancellationToken">Cancellation token for the HTTP request.</param>
    /// <response code="200">Returns ordered questions (with <c>correctOptionIndex</c> hidden for non-owners).</response>
    /// <response code="403">Authenticated caller does not own the draft quiz.</response>
    /// <response code="404">Quiz does not exist (or is a draft hidden from anonymous callers).</response>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<IReadOnlyList<QuestionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<QuestionResponse>>> GetAll(
        Guid quizId,
        CancellationToken cancellationToken)
    {
        Guid? currentUserId = User.TryGetUserId(out var userId) ? userId : null;
        var isAdmin = User.IsInRole(nameof(UserRole.Admin));

        var questions = await questionService.GetQuestionsAsync(quizId, currentUserId, isAdmin, cancellationToken);
        return Ok(questions);
    }

    /// <summary>
    /// Returns a single question belonging to a quiz. Correct answers are returned only to the quiz owner or an Admin.
    /// </summary>
    /// <param name="quizId">Parent quiz identifier.</param>
    /// <param name="questionId">Question identifier within the quiz.</param>
    /// <param name="cancellationToken">Cancellation token for the HTTP request.</param>
    /// <response code="200">Returns the requested question (with <c>correctOptionIndex</c> hidden for non-owners).</response>
    /// <response code="403">Authenticated caller does not own the draft quiz.</response>
    /// <response code="404">Quiz or question does not exist.</response>
    [HttpGet("{questionId:guid}")]
    [AllowAnonymous]
    [ProducesResponseType<QuestionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<QuestionResponse>> GetById(
        Guid quizId,
        Guid questionId,
        CancellationToken cancellationToken)
    {
        Guid? currentUserId = User.TryGetUserId(out var userId) ? userId : null;
        var isAdmin = User.IsInRole(nameof(UserRole.Admin));

        var question = await questionService.GetQuestionByIdAsync(quizId, questionId, currentUserId, isAdmin, cancellationToken);
        return Ok(question);
    }

    /// <summary>
    /// Adds a question to a quiz and normalizes question ordering. Allowed only for the quiz owner or an Admin.
    /// </summary>
    /// <param name="quizId">Parent quiz identifier.</param>
    /// <param name="request">Question prompt, options, correct option index, time limit, base points, and optional order index.</param>
    /// <param name="cancellationToken">Cancellation token for the HTTP request.</param>
    /// <response code="201">Question created successfully.</response>
    /// <response code="400">Validation failed for prompt, options, answer index, time limit, points, or order index.</response>
    /// <response code="401">Missing or invalid JWT Bearer token.</response>
    /// <response code="403">Caller is neither the quiz owner nor an Admin.</response>
    /// <response code="404">Parent quiz does not exist.</response>
    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.CreatorOrAdmin)]
    [ProducesResponseType<QuestionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<QuestionResponse>> Create(
        Guid quizId,
        [FromBody] CreateQuestionRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(createValidator, request, cancellationToken);
        if (validationError is not null)
        {
            return validationError;
        }

        var actorId = User.GetUserId();
        var isAdmin = User.IsInRole(nameof(UserRole.Admin));

        var question = await questionService.CreateQuestionAsync(quizId, actorId, isAdmin, request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { quizId, questionId = question.Id }, question);
    }

    /// <summary>
    /// Updates a question and optionally moves it to a new order position. Allowed only for the quiz owner or an Admin.
    /// </summary>
    /// <param name="quizId">Parent quiz identifier.</param>
    /// <param name="questionId">Question identifier to update.</param>
    /// <param name="request">Updated question content, options, answer index, time limit, points, and optional order index.</param>
    /// <param name="cancellationToken">Cancellation token for the HTTP request.</param>
    /// <response code="200">Question updated successfully.</response>
    /// <response code="400">Validation failed for the updated question payload.</response>
    /// <response code="401">Missing or invalid JWT Bearer token.</response>
    /// <response code="403">Caller is neither the quiz owner nor an Admin.</response>
    /// <response code="404">Parent quiz or question does not exist.</response>
    [HttpPut("{questionId:guid}")]
    [Authorize(Policy = AuthorizationPolicies.CreatorOrAdmin)]
    [ProducesResponseType<QuestionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<QuestionResponse>> Update(
        Guid quizId,
        Guid questionId,
        [FromBody] UpdateQuestionRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(updateValidator, request, cancellationToken);
        if (validationError is not null)
        {
            return validationError;
        }

        var actorId = User.GetUserId();
        var isAdmin = User.IsInRole(nameof(UserRole.Admin));

        var question = await questionService.UpdateQuestionAsync(quizId, questionId, actorId, isAdmin, request, cancellationToken);
        return Ok(question);
    }

    /// <summary>
    /// Deletes a question and compacts remaining order indexes. Allowed only for the quiz owner or an Admin.
    /// </summary>
    /// <param name="quizId">Parent quiz identifier.</param>
    /// <param name="questionId">Question identifier to delete.</param>
    /// <param name="cancellationToken">Cancellation token for the HTTP request.</param>
    /// <response code="204">Question deleted and remaining order indexes compacted.</response>
    /// <response code="401">Missing or invalid JWT Bearer token.</response>
    /// <response code="403">Caller is neither the quiz owner nor an Admin.</response>
    /// <response code="404">Parent quiz or question does not exist.</response>
    /// <response code="409">Cannot delete the last question of a published quiz or a question with recorded answers.</response>
    [HttpDelete("{questionId:guid}")]
    [Authorize(Policy = AuthorizationPolicies.CreatorOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(
        Guid quizId,
        Guid questionId,
        CancellationToken cancellationToken)
    {
        var actorId = User.GetUserId();
        var isAdmin = User.IsInRole(nameof(UserRole.Admin));

        await questionService.DeleteQuestionAsync(quizId, questionId, actorId, isAdmin, cancellationToken);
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
