using QuizPulse.Api.DTOs.Tags;

namespace QuizPulse.Api.Services.Tags;

public interface ITagService
{
    Task<IReadOnlyList<TagResponse>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<TagResponse> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<TagResponse> CreateAsync(CreateTagRequest request, CancellationToken cancellationToken = default);

    Task DeleteAsync(int id, CancellationToken cancellationToken = default);
}
