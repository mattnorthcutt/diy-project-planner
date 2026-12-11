using System.Net;
using System.Net.Http.Json;
using DiyPlanner.Api.Dtos;
using Xunit;

namespace DiyPlanner.Api.Tests;

public sealed class ProjectSummaryTests(ProjectApiFixture fixture) : IClassFixture<ProjectApiFixture>
{
    [PostgreSqlFact]
    public async Task SummaryMatchesDedicatedEndpointsAndIsOwnerScoped()
    {
        var (_, owner) = await fixture.CreateCallerAsync();
        var (_, stranger) = await fixture.CreateCallerAsync();
        using var created = await owner.PostAsJsonAsync("/api/projects", new { name = "Bench", category = "Wood" });
        created.EnsureSuccessStatusCode();
        var project = (await created.Content.ReadFromJsonAsync<ProjectDetailDto>())!;
        var path = created.Headers.Location!.AbsolutePath;
        var summary = path + "/summary";
        Assert.Equal(new ProjectSummaryDto(project, new StepProgressDto(0, 0), new MaterialTotalsDto(0m, 0m)),
            await owner.GetFromJsonAsync<ProjectSummaryDto>(summary));

        using var step = await owner.PostAsJsonAsync(path + "/steps", new { title = "Measure", position = 1 });
        step.EnsureSuccessStatusCode();
        using var completion = await owner.PatchAsJsonAsync(step.Headers.Location + "/completion", new { isCompleted = true });
        completion.EnsureSuccessStatusCode();
        using var material = await owner.PostAsJsonAsync(path + "/materials",
            new { name = "Wood", quantity = 2, estimatedCost = 2.25m, actualCost = 2.15m });
        material.EnsureSuccessStatusCode();

        var progress = (await owner.GetFromJsonAsync<StepProgressDto>(path + "/steps/progress"))!;
        var totals = (await owner.GetFromJsonAsync<MaterialTotalsDto>(path + "/materials/totals"))!;
        Assert.Equal(new ProjectSummaryDto(project, progress, totals), await owner.GetFromJsonAsync<ProjectSummaryDto>(summary));

        using var foreign = await stranger.GetAsync(summary);
        using var missing = await owner.GetAsync("/api/projects/0/summary");
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }
}
