using System.Linq.Expressions;
using DiyPlanner.Api.Data;
using DiyPlanner.Api.Dtos;
using DiyPlanner.Api.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DiyPlanner.Api.Services;

public sealed class StepService(AppDbContext db, ICurrentUser currentUser) : IStepService
{
    private static readonly Expression<Func<Step, StepDto>> ProjectResponse =
        item => new StepDto(item.Id, item.ProjectId, item.Position, item.Title, item.Description, item.IsCompleted, item.CreatedAt);

    public async Task<List<StepDto>?> GetAllAsync(int projectId, CancellationToken cancellationToken)
    {
        if (!await OwnedProject(projectId).AnyAsync(cancellationToken))
            return null;

        return await OwnedItems(projectId).OrderBy(item => item.Position)
            .Select(ProjectResponse).ToListAsync(cancellationToken);
    }

    public Task<StepDto?> GetAsync(int projectId, int id, CancellationToken cancellationToken) =>
        OwnedItems(projectId).Where(item => item.Id == id)
            .Select(ProjectResponse).SingleOrDefaultAsync(cancellationToken);

    public Task<StepProgressDto?> GetStepProgressAsync(int projectId, CancellationToken cancellationToken) =>
        OwnedProject(projectId).Select(project => new StepProgressDto(project.Steps.Count(item => item.IsCompleted), project.Steps.Count()))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<StepDto?> CreateAsync(int projectId, SaveStepDto request, CancellationToken cancellationToken)
    {
        if (!await OwnedProject(projectId).AnyAsync(cancellationToken))
            return null;

        var item = new Step
        {
            ProjectId = projectId,
            Position = request.Position,
            Title = request.Title.Trim(),
            Description = request.Description,
        };
        db.Steps.Add(item);
        await SavePositionAsync(cancellationToken);
        return ToResponse(item);
    }

    public async Task<StepDto?> UpdateAsync(int projectId, int id, SaveStepDto request, CancellationToken cancellationToken)
    {
        var item = await FindAsync(projectId, id, cancellationToken);
        if (item is null)
            return null;

        item.Position = request.Position;
        item.Title = request.Title.Trim();
        item.Description = request.Description;
        await SavePositionAsync(cancellationToken);
        return ToResponse(item);
    }

    public async Task<StepDto?> UpdateStatusAsync(int projectId, int id, UpdateStepStatusDto request,
        CancellationToken cancellationToken)
    {
        var item = await FindAsync(projectId, id, cancellationToken);
        if (item is null)
            return null;

        item.IsCompleted = request.IsCompleted!.Value;
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(item);
    }

    public async Task<bool> DeleteAsync(int projectId, int id, CancellationToken cancellationToken) =>
        await OwnedItems(projectId).Where(item => item.Id == id).ExecuteDeleteAsync(cancellationToken) != 0;

    private async Task SavePositionAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_Steps_ProjectId_Position" })
        {
            throw new StepPositionConflictException(exception);
        }
    }

    private IQueryable<Project> OwnedProject(int projectId) =>
        db.Projects.Where(project => project.Id == projectId && project.UserId == currentUser.UserId);

    private IQueryable<Step> OwnedItems(int projectId) =>
        db.Steps.Where(item => item.ProjectId == projectId && item.Project.UserId == currentUser.UserId);

    private Task<Step?> FindAsync(int projectId, int id, CancellationToken cancellationToken) =>
        OwnedItems(projectId).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);

    private static StepDto ToResponse(Step item) =>
        new(item.Id, item.ProjectId, item.Position, item.Title, item.Description, item.IsCompleted, item.CreatedAt);
}

internal sealed class StepPositionConflictException(Exception innerException)
    : Exception("Step position is already in use.", innerException);
