using DiyPlanner.Api.Dtos;

namespace DiyPlanner.Api.Services;

public interface IStepService
{
    Task<List<StepDto>?> GetAllAsync(int projectId, CancellationToken cancellationToken);
    Task<StepDto?> GetAsync(int projectId, int id, CancellationToken cancellationToken);
    Task<StepProgressDto?> GetStepProgressAsync(int projectId, CancellationToken cancellationToken);
    Task<StepDto?> CreateAsync(int projectId, SaveStepDto request, CancellationToken cancellationToken);
    Task<StepDto?> UpdateAsync(int projectId, int id, SaveStepDto request, CancellationToken cancellationToken);
    Task<StepDto?> UpdateStatusAsync(int projectId, int id, UpdateStepStatusDto request, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(int projectId, int id, CancellationToken cancellationToken);
}
