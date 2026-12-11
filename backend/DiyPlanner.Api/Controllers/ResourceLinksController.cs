using DiyPlanner.Api.Dtos;
using DiyPlanner.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace DiyPlanner.Api.Controllers;

[ApiController]
[Route("api/projects/{projectId:int}/resource-links")]
[Route("api/projects/{projectId:int}/steps/{stepId:int}/resource-links")]
public sealed class ResourceLinksController(IResourceLinkService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<ResourceLinkDto>>> GetAll(
        int projectId, [FromRoute] int? stepId, CancellationToken cancellationToken)
    {
        var result = await service.GetAllAsync(projectId, stepId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ResourceLinkDto>> Get(
        int projectId, [FromRoute] int? stepId, int id, CancellationToken cancellationToken)
    {
        var result = await service.GetAsync(projectId, stepId, id, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<ResourceLinkDto>> Create(
        int projectId, [FromRoute] int? stepId, SaveResourceLinkDto request, CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(projectId, stepId, request, cancellationToken);
        return result is null ? NotFound() : CreatedAtAction(nameof(Get), new { projectId, stepId, id = result.Id }, result);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ResourceLinkDto>> Update(
        int projectId, [FromRoute] int? stepId, int id, SaveResourceLinkDto request, CancellationToken cancellationToken)
    {
        var result = await service.UpdateAsync(projectId, stepId, id, request, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(
        int projectId, [FromRoute] int? stepId, int id, CancellationToken cancellationToken)
    {
        return await service.DeleteAsync(projectId, stepId, id, cancellationToken) ? NoContent() : NotFound();
    }
}
