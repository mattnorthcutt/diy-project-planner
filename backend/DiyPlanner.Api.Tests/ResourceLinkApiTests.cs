using System.Net;
using System.Net.Http.Json;
using DiyPlanner.Api.Dtos;
using DiyPlanner.Api.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace DiyPlanner.Api.Tests;

public sealed class ResourceLinkApiTests(ProjectApiFixture fixture) : IClassFixture<ProjectApiFixture>
{
    [PostgreSqlFact]
    public async Task BothParentTypesSupportCrudAndStepDeletionCascades()
    {
        var (_, owner) = await fixture.CreateCallerAsync();
        var (project, step) = await CreateParentsAsync(owner);
        var directPath = project + "/resource-links";
        var nestedPath = step + "/resource-links";
        var request = new { label = " Guide ", url = "https://example.org/guide?a=1" };
        using var direct = await owner.PostAsJsonAsync(directPath, request);
        using var nested = await owner.PostAsJsonAsync(nestedPath, request);
        Assert.Equal(HttpStatusCode.Created, direct.StatusCode);
        Assert.Equal(HttpStatusCode.Created, nested.StatusCode);

        var directLink = (await owner.GetFromJsonAsync<ResourceLinkDto>(direct.Headers.Location))!;
        var stepLink = (await owner.GetFromJsonAsync<ResourceLinkDto>(nested.Headers.Location))!;
        Assert.Equal("Guide", directLink.Label);
        Assert.NotNull(directLink.ProjectId);
        Assert.Null(directLink.StepId);
        Assert.NotNull(stepLink.StepId);
        Assert.Null(stepLink.ProjectId);
        Assert.Equal(directLink, Assert.Single((await owner.GetFromJsonAsync<List<ResourceLinkDto>>(directPath))!));
        Assert.Equal(stepLink, Assert.Single((await owner.GetFromJsonAsync<List<ResourceLinkDto>>(nestedPath))!));

        var updated = new { label = "New guide", url = "http://example.org/new" };
        using var directPut = await owner.PutAsJsonAsync(direct.Headers.Location, updated);
        using var stepPut = await owner.PutAsJsonAsync(nested.Headers.Location, updated);
        Assert.Equal(HttpStatusCode.OK, directPut.StatusCode);
        Assert.Equal(HttpStatusCode.OK, stepPut.StatusCode);
        Assert.Equal(updated.url, (await stepPut.Content.ReadFromJsonAsync<ResourceLinkDto>())!.Url);

        using var stepDeleted = await owner.DeleteAsync(step);
        Assert.Equal(HttpStatusCode.NoContent, stepDeleted.StatusCode);
        await using var db = fixture.OpenDb();
        Assert.False(await db.ResourceLinks.AnyAsync(link => link.Id == stepLink.Id));
        Assert.True(await db.ResourceLinks.AnyAsync(link => link.Id == directLink.Id));
        using var deleted = await owner.DeleteAsync(direct.Headers.Location);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        using var missing = await owner.GetAsync(direct.Headers.Location);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [PostgreSqlFact]
    public async Task LinksRejectInvalidUrlsOverpostingForeignOwnersAndMismatchedParents()
    {
        var (_, owner) = await fixture.CreateCallerAsync();
        var (_, stranger) = await fixture.CreateCallerAsync();
        var (project, step) = await CreateParentsAsync(owner);
        var (otherProject, _) = await CreateParentsAsync(owner);
        var directPath = project + "/resource-links";
        var nestedPath = step + "/resource-links";
        foreach (var url in new[] { "/relative", "ftp://example.org", "javascript:alert(1)", "https://", "https://example.org/a b" })
        {
            using var invalid = await owner.PostAsJsonAsync(directPath, new { label = "Guide", url });
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var blank = await owner.PostAsJsonAsync(directPath, new { label = " ", url = "https://example.org" });
        using var overpost = await owner.PostAsJsonAsync(nestedPath,
            new { label = "Guide", url = "https://example.org", projectId = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, overpost.StatusCode);

        var valid = new { label = "Guide", url = "https://example.org" };
        using var missing = await owner.PostAsJsonAsync(project + "/steps/0/resource-links", valid);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var created = await owner.PostAsJsonAsync(nestedPath, valid);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var link = (await created.Content.ReadFromJsonAsync<ResourceLinkDto>())!;
        using var wrongParent = await owner.GetAsync(directPath + "/" + link.Id);
        using var wrongProject = await owner.PutAsJsonAsync(otherProject + "/steps/" + link.StepId + "/resource-links/" + link.Id, valid);
        using var foreignCollection = await stranger.GetAsync(directPath);
        using var foreignWrite = await stranger.DeleteAsync(created.Headers.Location);
        Assert.Equal(HttpStatusCode.NotFound, wrongParent.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, wrongProject.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignCollection.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignWrite.StatusCode);
    }

    [PostgreSqlFact]
    public async Task PostgreSqlRejectsLinksWithBothParentsOrNeitherParent()
    {
        var (_, owner) = await fixture.CreateCallerAsync();
        var (project, step) = await CreateParentsAsync(owner);
        var projectId = (await owner.GetFromJsonAsync<ProjectDetailDto>(project))!.Id;
        var stepId = (await owner.GetFromJsonAsync<StepDto>(step))!.Id;
        foreach (var link in new[]
        {
            new ResourceLink { Label = "Both", Url = "https://example.org", ProjectId = projectId, StepId = stepId },
            new ResourceLink { Label = "Neither", Url = "https://example.org" }
        })
        {
            await using var db = fixture.OpenDb();
            db.ResourceLinks.Add(link);
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            var postgres = Assert.IsType<PostgresException>(error.InnerException);
            Assert.Equal(PostgresErrorCodes.CheckViolation, postgres.SqlState);
            Assert.Equal("CK_ResourceLink_ExactlyOneParent", postgres.ConstraintName);
        }
    }

    private static async Task<(string Project, string Step)> CreateParentsAsync(HttpClient client)
    {
        using var project = await client.PostAsJsonAsync("/api/projects", new { name = "Bench", category = "Wood" });
        project.EnsureSuccessStatusCode();
        var projectPath = project.Headers.Location!.AbsolutePath;
        using var step = await client.PostAsJsonAsync(projectPath + "/steps", new { title = "Measure", position = 1 });
        step.EnsureSuccessStatusCode();
        return (projectPath, step.Headers.Location!.AbsolutePath);
    }
}
