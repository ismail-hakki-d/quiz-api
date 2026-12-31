using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuizPulse.Api.Authorization;
using QuizPulse.Api.DTOs.Tags;
using QuizPulse.Api.Services.Tags;

namespace QuizPulse.Api.Controllers;

/// <summary>
/// Manages quiz categorization tags and usage statistics.
/// </summary>
[ApiController]
[Route("api/tags")]
[Produces("application/json")]
public sealed class TagsController(
    ITagService tagService,
    IValidator<CreateTagRequest> createValidator) : ControllerBase
{
    /// <summary>
    /// Lists all tags ordered alphabetically along with their quiz usage counts.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token for the HTTP request.</param>
    /// <response code="200">Returns all tags with usage counts.</response>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<IReadOnlyList<TagResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TagResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var tags = await tagService.GetAllAsync(cancellationToken);
        return Ok(tags);
    }

    /// <summary>
    /// Returns a single tag and its quiz usage count.
    /// </summary>
    /// <param name="id">Numeric tag identifier.</param>
    /// <param name="cancellationToken">Cancellation token for the HTTP request.</param>
    /// <response code="200">Returns the requested tag.</response>
    /// <response code="404">Tag with the specified ID does not exist.</response>
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    [ProducesResponseType<TagResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TagResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var tag = await tagService.GetByIdAsync(id, cancellationToken);
        return Ok(tag);
    }

    /// <summary>
    /// Creates a new tag. Restricted to Creator and Admin accounts.
    /// </summary>
    /// <param name="request">Tag creation payload containing the unique tag name.</param>
    /// <param name="cancellationToken">Cancellation token for the HTTP request.</param>
    /// <response code="201">Tag created successfully.</response>
    /// <response code="400">Validation failed for the tag name.</response>
    /// <response code="401">Missing or invalid JWT Bearer token.</response>
    /// <response code="403">Caller lacks the Creator or Admin role.</response>
    /// <response code="409">A tag with the same name already exists (case-insensitive).</response>
    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.CreatorOrAdmin)]
    [ProducesResponseType<TagResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TagResponse>> Create(
        [FromBody] CreateTagRequest request,
        CancellationToken cancellationToken)
    {
        var result = await createValidator.ValidateAsync(request, cancellationToken);
        if (!result.IsValid)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(error.PropertyName, error.ErrorMessage);
            }

            return ValidationProblem(ModelState);
        }

        var tag = await tagService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = tag.Id }, tag);
    }

    /// <summary>
    /// Deletes a tag and removes its associations from quizzes. Restricted to Admin accounts.
    /// </summary>
    /// <param name="id">Numeric tag identifier to delete.</param>
    /// <param name="cancellationToken">Cancellation token for the HTTP request.</param>
    /// <response code="204">Tag deleted successfully.</response>
    /// <response code="401">Missing or invalid JWT Bearer token.</response>
    /// <response code="403">Caller does not have the Admin role.</response>
    /// <response code="404">Tag with the specified ID does not exist.</response>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await tagService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
