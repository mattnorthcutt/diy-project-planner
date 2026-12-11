using DiyPlanner.Api.Dtos;

namespace DiyPlanner.Api.Services;

public interface IMaterialService
{
    Task<List<MaterialDto>?> GetAllAsync(int projectId, CancellationToken cancellationToken);
    Task<MaterialDto?> GetAsync(int projectId, int id, CancellationToken cancellationToken);
    Task<MaterialTotalsDto?> GetMaterialTotalsAsync(int projectId, CancellationToken cancellationToken);
    Task<MaterialDto?> CreateAsync(int projectId, SaveMaterialDto request, CancellationToken cancellationToken);
    Task<MaterialDto?> UpdateAsync(int projectId, int id, SaveMaterialDto request, CancellationToken cancellationToken);
    Task<MaterialDto?> UpdateStatusAsync(int projectId, int id, UpdateMaterialStatusDto request, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(int projectId, int id, CancellationToken cancellationToken);
}
