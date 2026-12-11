using DiyPlanner.Api.Dtos;

namespace DiyPlanner.Api.Services;

public interface IProjectService
{
    Task<List<ProjectListDto>> GetAllAsync(ProjectQueryDto query, CancellationToken cancellationToken);
    Task<ProjectDetailDto?> GetAsync(int id, CancellationToken cancellationToken);
    Task<ProjectSummaryDto?> GetSummaryAsync(int id, CancellationToken cancellationToken);
    Task<ProjectDetailDto> CreateAsync(CreateProjectDto request, CancellationToken cancellationToken);
    Task<ProjectDetailDto?> UpdateAsync(int id, UpdateProjectDto request, CancellationToken cancellationToken);
    Task<ProjectDetailDto?> UpdateStatusAsync(int id, UpdateProjectStatusDto request, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken);
}
