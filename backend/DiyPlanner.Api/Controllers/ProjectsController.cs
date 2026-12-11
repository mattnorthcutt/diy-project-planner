using DiyPlanner.Api.Dtos;
using DiyPlanner.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace DiyPlanner.Api.Controllers;

[ApiController]
[Route("api/projects")]
public sealed class ProjectsController(IProjectService projects) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<ProjectListDto>>> GetAll(
        [FromQuery] ProjectQueryDto query, CancellationToken cancellationToken)
    {
        return Ok(await projects.GetAllAsync(query, cancellationToken));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProjectDetailDto>> Get(int id, CancellationToken cancellationToken)
    {
        var project = await projects.GetAsync(id, cancellationToken);
        return project is null ? NotFound() : Ok(project);
    }

    [HttpGet("{id:int}/summary")]
    public async Task<ActionResult<ProjectSummaryDto>> GetSummary(int id, CancellationToken cancellationToken)
    {
        var summary = await projects.GetSummaryAsync(id, cancellationToken);
        return summary is null ? NotFound() : Ok(summary);
    }

    [HttpPost]
    public async Task<ActionResult<ProjectDetailDto>> Create(
        CreateProjectDto request, CancellationToken cancellationToken)
    {
        var project = await projects.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = project.Id }, project);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ProjectDetailDto>> Update(
        int id, UpdateProjectDto request, CancellationToken cancellationToken)
    {
        var project = await projects.UpdateAsync(id, request, cancellationToken);
        return project is null ? NotFound() : Ok(project);
    }

    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<ProjectDetailDto>> UpdateStatus(
        int id, UpdateProjectStatusDto request, CancellationToken cancellationToken)
    {
        var project = await projects.UpdateStatusAsync(id, request, cancellationToken);
        return project is null ? NotFound() : Ok(project);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        return await projects.DeleteAsync(id, cancellationToken) ? NoContent() : NotFound();
    }
}
