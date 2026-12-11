using DiyPlanner.Api.Dtos;
using DiyPlanner.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace DiyPlanner.Api.Controllers;

[ApiController]
[Route("api/projects/{projectId:int}/steps")]
public sealed class StepsController(IStepService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<StepDto>>> GetAll(int projectId, CancellationToken cancellationToken)
    {
        var result = await service.GetAllAsync(projectId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<StepDto>> Get(int projectId, int id, CancellationToken cancellationToken)
    {
        var result = await service.GetAsync(projectId, id, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("progress")]
    public async Task<ActionResult<StepProgressDto>> GetStepProgress(int projectId, CancellationToken cancellationToken)
    {
        var result = await service.GetStepProgressAsync(projectId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<StepDto>> Create(int projectId, SaveStepDto request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await service.CreateAsync(projectId, request, cancellationToken);
            return result is null ? NotFound() : CreatedAtAction(nameof(Get), new { projectId, id = result.Id }, result);
        }
        catch (StepPositionConflictException)
        {
            return Problem(statusCode: 409, title: "Step position is already in use.");
        }
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<StepDto>> Update(int projectId, int id, SaveStepDto request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await service.UpdateAsync(projectId, id, request, cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (StepPositionConflictException)
        {
            return Problem(statusCode: 409, title: "Step position is already in use.");
        }
    }

    [HttpPatch("{id:int}/completion")]
    public async Task<ActionResult<StepDto>> UpdateStatus(int projectId, int id, UpdateStepStatusDto request, CancellationToken cancellationToken)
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
