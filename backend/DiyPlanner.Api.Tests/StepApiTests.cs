using System.Net;
using System.Net.Http.Json;
using DiyPlanner.Api.Dtos;
using Xunit;

namespace DiyPlanner.Api.Tests;

public sealed class StepApiTests(ProjectApiFixture fixture) : IClassFixture<ProjectApiFixture>
{
    [PostgreSqlFact]
    public async Task StepsRoundTripInPositionOrderAndProgressTracksCompletion()
    {
        var (_, owner) = await fixture.CreateCallerAsync();
        var path = await CreateStepsPathAsync(owner);
        Assert.Equal(new StepProgressDto(0, 0), await owner.GetFromJsonAsync<StepProgressDto>(path + "/progress"));

        using var second = await owner.PostAsJsonAsync(path, new { title = "Second", position = 2 });
        using var first = await owner.PostAsJsonAsync(path, new { title = "First", position = 1 });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var firstUri = first.Headers.Location!;
        var secondUri = second.Headers.Location!;
        var ordered = await owner.GetFromJsonAsync<List<StepDto>>(path);
        Assert.Equal(new[] { 1, 2 }, ordered!.Select(step => step.Position));

        using var conflict = await owner.PutAsJsonAsync(secondUri, new { title = "Collision", position = 1 });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        using var update = await owner.PutAsJsonAsync(secondUri, new { title = "Updated", position = 3 });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal("Updated", (await owner.GetFromJsonAsync<StepDto>(secondUri))!.Title);

        using var patch = await owner.PatchAsJsonAsync(firstUri + "/completion", new { isCompleted = true });
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);
        Assert.Equal(new StepProgressDto(1, 2), await owner.GetFromJsonAsync<StepProgressDto>(path + "/progress"));
        using var delete = await owner.DeleteAsync(firstUri);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(new StepProgressDto(0, 1), await owner.GetFromJsonAsync<StepProgressDto>(path + "/progress"));
    }

    [PostgreSqlFact]
    public async Task StepRequestsRejectInvalidInputsForeignOwnersAndWrongParents()
    {
        var (_, owner) = await fixture.CreateCallerAsync();
        var (_, stranger) = await fixture.CreateCallerAsync();
        var path = await CreateStepsPathAsync(owner);
        var wrongPath = await CreateStepsPathAsync(owner);
        using var invalid = await owner.PostAsJsonAsync(path, new { title = " ", position = 0 });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var overpost = await owner.PostAsJsonAsync(path, new { title = "Valid", position = 1, projectId = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, overpost.StatusCode);

        var request = new { title = "Valid", position = 1 };
        using var missing = await owner.PostAsJsonAsync("/api/projects/0/steps", request);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var created = await owner.PostAsJsonAsync(path, request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var duplicate = await owner.PostAsJsonAsync(path, request);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        using var foreignList = await stranger.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, foreignList.StatusCode);
        using var foreign = await stranger.DeleteAsync(created.Headers.Location);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        var step = (await created.Content.ReadFromJsonAsync<StepDto>())!;
        using var wrongParent = await owner.PatchAsJsonAsync(wrongPath + "/" + step.Id + "/completion",
            new { isCompleted = true });
        Assert.Equal(HttpStatusCode.NotFound, wrongParent.StatusCode);
    }

    private static async Task<string> CreateStepsPathAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/projects", new { name = "Bench", category = "Wood" });
        response.EnsureSuccessStatusCode();
        return response.Headers.Location!.AbsolutePath + "/steps";
    }
}
