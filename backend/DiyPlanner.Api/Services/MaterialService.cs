using System.Linq.Expressions;
using DiyPlanner.Api.Data;
using DiyPlanner.Api.Dtos;
using DiyPlanner.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DiyPlanner.Api.Services;

public sealed class MaterialService(AppDbContext db, ICurrentUser currentUser) : IMaterialService
{
    private static readonly Expression<Func<Material, MaterialDto>> ProjectResponse =
        item => new MaterialDto(item.Id, item.ProjectId, item.Name, item.Quantity, item.EstimatedCost, item.ActualCost, item.IsPurchased);

    public async Task<List<MaterialDto>?> GetAllAsync(int projectId, CancellationToken cancellationToken)
    {
        if (!await OwnedProject(projectId).AnyAsync(cancellationToken))
            return null;

        return await OwnedItems(projectId).OrderBy(item => item.Id)
            .Select(ProjectResponse).ToListAsync(cancellationToken);
    }

    public Task<MaterialDto?> GetAsync(int projectId, int id, CancellationToken cancellationToken) =>
        OwnedItems(projectId).Where(item => item.Id == id)
            .Select(ProjectResponse).SingleOrDefaultAsync(cancellationToken);

    public Task<MaterialTotalsDto?> GetMaterialTotalsAsync(int projectId, CancellationToken cancellationToken) =>
        OwnedProject(projectId).Select(project => new MaterialTotalsDto(project.Materials.Sum(item => item.EstimatedCost), project.Materials.Sum(item => item.ActualCost) ?? 0m))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<MaterialDto?> CreateAsync(int projectId, SaveMaterialDto request, CancellationToken cancellationToken)
    {
        if (!await OwnedProject(projectId).AnyAsync(cancellationToken))
            return null;

        var item = new Material
        {
            ProjectId = projectId,
            Name = request.Name.Trim(),
            Quantity = request.Quantity!.Value,
            EstimatedCost = request.EstimatedCost!.Value,
            ActualCost = request.ActualCost,
        };
        db.Materials.Add(item);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(item);
    }

    public async Task<MaterialDto?> UpdateAsync(int projectId, int id, SaveMaterialDto request, CancellationToken cancellationToken)
    {
        var item = await FindAsync(projectId, id, cancellationToken);
        if (item is null)
            return null;

        item.Name = request.Name.Trim();
        item.Quantity = request.Quantity!.Value;
        item.EstimatedCost = request.EstimatedCost!.Value;
        item.ActualCost = request.ActualCost;
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(item);
    }

    public async Task<MaterialDto?> UpdateStatusAsync(int projectId, int id, UpdateMaterialStatusDto request,
        CancellationToken cancellationToken)
    {
        var item = await FindAsync(projectId, id, cancellationToken);
        if (item is null)
            return null;

        item.IsPurchased = request.IsPurchased!.Value;
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(item);
    }

    public async Task<bool> DeleteAsync(int projectId, int id, CancellationToken cancellationToken) =>
        await OwnedItems(projectId).Where(item => item.Id == id).ExecuteDeleteAsync(cancellationToken) != 0;

    private IQueryable<Project> OwnedProject(int projectId) =>
        db.Projects.Where(project => project.Id == projectId && project.UserId == currentUser.UserId);

    private IQueryable<Material> OwnedItems(int projectId) =>
        db.Materials.Where(item => item.ProjectId == projectId && item.Project.UserId == currentUser.UserId);

    private Task<Material?> FindAsync(int projectId, int id, CancellationToken cancellationToken) =>
        OwnedItems(projectId).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);

    private static MaterialDto ToResponse(Material item) =>
        new(item.Id, item.ProjectId, item.Name, item.Quantity, item.EstimatedCost, item.ActualCost, item.IsPurchased);
}
