using DiyPlanner.Api.Dtos;
using DiyPlanner.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace DiyPlanner.Api.Controllers;

[ApiController]
[Route("api/projects/{projectId:int}/materials")]
public sealed class MaterialsController(IMaterialService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<MaterialDto>>> GetAll(int projectId, CancellationToken cancellationToken)
    {
        var result = await service.GetAllAsync(projectId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<MaterialDto>> Get(int projectId, int id, CancellationToken cancellationToken)
    {
        var result = await service.GetAsync(projectId, id, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("totals")]
    public async Task<ActionResult<MaterialTotalsDto>> GetMaterialTotals(int projectId, CancellationToken cancellationToken)
    {
        var result = await service.GetMaterialTotalsAsync(projectId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<MaterialDto>> Create(int projectId, SaveMaterialDto request, CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(projectId, request, cancellationToken);
        return result is null ? NotFound() : CreatedAtAction(nameof(Get), new { projectId, id = result.Id }, result);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<MaterialDto>> Update(int projectId, int id, SaveMaterialDto request, CancellationToken cancellationToken)
    {
        var result = await service.UpdateAsync(projectId, id, request, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPatch("{id:int}/purchase")]
    public async Task<ActionResult<MaterialDto>> UpdateStatus(int projectId, int id, UpdateMaterialStatusDto request, CancellationToken cancellationToken)
    {
        var result = await service.UpdateStatusAsync(projectId, id, request, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int projectId, int id, CancellationToken cancellationToken)
    {
        return await service.DeleteAsync(projectId, id, cancellationToken) ? NoContent() : NotFound();
    }
}
