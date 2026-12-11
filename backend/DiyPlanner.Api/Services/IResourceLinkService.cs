using DiyPlanner.Api.Dtos;

namespace DiyPlanner.Api.Services;

public interface IResourceLinkService
{
    Task<List<ResourceLinkDto>?> GetAllAsync(int projectId, int? stepId, CancellationToken cancellationToken);
    Task<ResourceLinkDto?> GetAsync(int projectId, int? stepId, int id, CancellationToken cancellationToken);
    Task<ResourceLinkDto?> CreateAsync(int projectId, int? stepId, SaveResourceLinkDto request, CancellationToken cancellationToken);
    Task<ResourceLinkDto?> UpdateAsync(int projectId, int? stepId, int id, SaveResourceLinkDto request, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(int projectId, int? stepId, int id, CancellationToken cancellationToken);
}
