using System.Linq.Expressions;
using DiyPlanner.Api.Data;
using DiyPlanner.Api.Dtos;
using DiyPlanner.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DiyPlanner.Api.Services;

public sealed class ResourceLinkService(AppDbContext db, ICurrentUser currentUser) : IResourceLinkService
{
    private static readonly Expression<Func<ResourceLink, ResourceLinkDto>> ProjectResponse =
        link => new ResourceLinkDto(link.Id, link.ProjectId, link.StepId, link.Label, link.Url);

    public async Task<List<ResourceLinkDto>?> GetAllAsync(int projectId, int? stepId, CancellationToken cancellationToken)
    {
        if (!await ParentExistsAsync(projectId, stepId, cancellationToken))
            return null;

        return await OwnedLinks(projectId, stepId).OrderBy(link => link.Id)
            .Select(ProjectResponse).ToListAsync(cancellationToken);
    }

    public Task<ResourceLinkDto?> GetAsync(int projectId, int? stepId, int id, CancellationToken cancellationToken) =>
        OwnedLinks(projectId, stepId).Where(link => link.Id == id)
            .Select(ProjectResponse).SingleOrDefaultAsync(cancellationToken);

    public async Task<ResourceLinkDto?> CreateAsync(int projectId, int? stepId, SaveResourceLinkDto request,
        CancellationToken cancellationToken)
    {
        if (!await ParentExistsAsync(projectId, stepId, cancellationToken))
            return null;

        var link = new ResourceLink
        {
            ProjectId = stepId is null ? projectId : null,
            StepId = stepId,
            Label = request.Label.Trim(),
            Url = request.Url
        };
        db.ResourceLinks.Add(link);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(link);
    }

    public async Task<ResourceLinkDto?> UpdateAsync(int projectId, int? stepId, int id, SaveResourceLinkDto request,
        CancellationToken cancellationToken)
    {
        var link = await OwnedLinks(projectId, stepId).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (link is null)
            return null;

        link.Label = request.Label.Trim();
        link.Url = request.Url;
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(link);
    }

    public async Task<bool> DeleteAsync(int projectId, int? stepId, int id, CancellationToken cancellationToken) =>
        await OwnedLinks(projectId, stepId).Where(link => link.Id == id).ExecuteDeleteAsync(cancellationToken) != 0;

    private Task<bool> ParentExistsAsync(int projectId, int? stepId, CancellationToken cancellationToken) =>
        stepId is int parentStepId
            ? db.Steps.AnyAsync(step => step.Id == parentStepId && step.ProjectId == projectId &&
                step.Project.UserId == currentUser.UserId, cancellationToken)
            : db.Projects.AnyAsync(project => project.Id == projectId && project.UserId == currentUser.UserId, cancellationToken);

    private IQueryable<ResourceLink> OwnedLinks(int projectId, int? stepId) =>
        stepId is int parentStepId
            ? db.ResourceLinks.Where(link => link.StepId == parentStepId && link.Step!.ProjectId == projectId &&
                link.Step.Project.UserId == currentUser.UserId)
            : db.ResourceLinks.Where(link => link.ProjectId == projectId && link.Project!.UserId == currentUser.UserId);

    private static ResourceLinkDto ToResponse(ResourceLink link) =>
        new(link.Id, link.ProjectId, link.StepId, link.Label, link.Url);
}
