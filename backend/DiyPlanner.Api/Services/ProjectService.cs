using DiyPlanner.Api.Data;
using DiyPlanner.Api.Dtos;
using DiyPlanner.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DiyPlanner.Api.Services;

public sealed class ProjectService(AppDbContext db, ICurrentUser currentUser) : IProjectService
{
    public Task<List<ProjectListDto>> GetAllAsync(ProjectQueryDto query, CancellationToken cancellationToken)
    {
        var projects = OwnedProjects().AsNoTracking();

        if (query.Status is { } status)
        {
            projects = projects.Where(p => p.Status == status);
        }

        if (query.Category is { } category)
        {
            var trimmedCategory = category.Trim();
            projects = projects.Where(p => p.Category == trimmedCategory);
        }

        return projects
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Select(p => new ProjectListDto(p.Id, p.Name, p.Category, p.Status, p.CreatedAt, p.UpdatedAt))
            .ToListAsync(cancellationToken);
    }

    public Task<ProjectDetailDto?> GetAsync(int id, CancellationToken cancellationToken)
    {
        return OwnedProjects().AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new ProjectDetailDto(p.Id, p.Name, p.Description, p.Category, p.Status, p.CreatedAt, p.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<ProjectSummaryDto?> GetSummaryAsync(int id, CancellationToken cancellationToken) =>
        OwnedProjects().Where(p => p.Id == id)
            .Select(p => new ProjectSummaryDto(
                new ProjectDetailDto(p.Id, p.Name, p.Description, p.Category, p.Status, p.CreatedAt, p.UpdatedAt),
                new StepProgressDto(p.Steps.Count(step => step.IsCompleted), p.Steps.Count()),
                new MaterialTotalsDto(p.Materials.Sum(material => material.EstimatedCost),
                    p.Materials.Sum(material => material.ActualCost) ?? 0m)))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<ProjectDetailDto> CreateAsync(CreateProjectDto request, CancellationToken cancellationToken)
    {
        var now = UtcNow();
        var project = new Project
        {
            UserId = currentUser.UserId,
            Name = request.Name.Trim(),
            Description = request.Description,
            Category = request.Category.Trim(),
            Status = request.Status,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Projects.Add(project);
        await db.SaveChangesAsync(cancellationToken);
        return ToDetail(project);
    }

    public async Task<ProjectDetailDto?> UpdateAsync(int id, UpdateProjectDto request, CancellationToken cancellationToken)
    {
        var project = await FindOwnedProjectAsync(id, cancellationToken);
        if (project is null)
        {
            return null;
        }

        project.Name = request.Name.Trim();
        project.Description = request.Description;
        project.Category = request.Category.Trim();
        project.Status = request.Status!.Value;
        project.UpdatedAt = UtcNow();

        await db.SaveChangesAsync(cancellationToken);
        return ToDetail(project);
    }

    public async Task<ProjectDetailDto?> UpdateStatusAsync(
        int id, UpdateProjectStatusDto request, CancellationToken cancellationToken)
    {
        var project = await FindOwnedProjectAsync(id, cancellationToken);
        if (project is null)
        {
            return null;
        }

        project.Status = request.Status!.Value;
        project.UpdatedAt = UtcNow();

        await db.SaveChangesAsync(cancellationToken);
        return ToDetail(project);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var project = await FindOwnedProjectAsync(id, cancellationToken);
        if (project is null)
        {
            return false;
        }

        db.Projects.Remove(project);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private IQueryable<Project> OwnedProjects()
    {
        var userId = currentUser.UserId;
        return db.Projects.Where(p => p.UserId == userId);
    }

    private Task<Project?> FindOwnedProjectAsync(int id, CancellationToken cancellationToken) =>
        OwnedProjects().SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    private static ProjectDetailDto ToDetail(Project project) =>
        new(project.Id, project.Name, project.Description, project.Category, project.Status,
            project.CreatedAt, project.UpdatedAt);

    private static DateTimeOffset UtcNow()
    {
        // PostgreSQL stores timestamps at microsecond precision (10 .NET ticks).
        var now = DateTimeOffset.UtcNow;
        return now.AddTicks(-(now.Ticks % 10));
    }
}
