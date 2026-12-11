using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DiyPlanner.Api.Dtos;
using DiyPlanner.Api.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DiyPlanner.Api.Tests;

public sealed class ProjectApiTests(ProjectApiFixture fixture) : IClassFixture<ProjectApiFixture>
{
    private const string Projects = "/api/projects";

    [PostgreSqlFact]
    public async Task CreateReturnsLocationAndPersistsServerManagedFields()
    {
        var (userId, client) = await fixture.CreateCallerAsync();
        using var caller = client;

        var before = DateTimeOffset.UtcNow.AddSeconds(-1);
        using var response = await caller.PostAsJsonAsync(Projects,
            new { name = "  Wall Shelf  ", category = " Wood ", description = "Shelf plan" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<ProjectDetailDto>())!;
        Assert.True(created.Id > 0);
        Assert.Equal("Wall Shelf", created.Name);
        Assert.Equal("Wood", created.Category);
        Assert.Equal("Shelf plan", created.Description);
        Assert.Equal(ProjectStatus.NotStarted, created.Status);
        Assert.Equal(created.CreatedAt, created.UpdatedAt);
        Assert.Equal(TimeSpan.Zero, created.CreatedAt.Offset);
        Assert.InRange(created.CreatedAt, before, DateTimeOffset.UtcNow);
        Assert.EndsWith($"{Projects}/{created.Id}", response.Headers.Location!.ToString());
        Assert.Equal(created, await caller.GetFromJsonAsync<ProjectDetailDto>(response.Headers.Location));

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.False(json.RootElement.TryGetProperty("userId", out _));
        await using var db = fixture.OpenDb();
        var saved = await db.Projects.SingleAsync(p => p.Id == created.Id);
        Assert.Equal(userId, saved.UserId);
        Assert.Equal(created.CreatedAt, saved.CreatedAt);
        Assert.Equal(created.UpdatedAt, saved.UpdatedAt);
    }

    [PostgreSqlFact]
    public async Task InvalidInputAndServerManagedRequestFieldsReturnBadRequest()
    {
        var (userId, client) = await fixture.CreateCallerAsync();
        using var caller = client;
        var (otherUserId, otherClient) = await fixture.CreateCallerAsync();
        using var other = otherClient;
        object[] invalidRequests =
        [
            new { category = "Wood" },
            new { name = "Shelf" },
            new { name = "", category = "Wood" },
            new { name = "\u00a0\u2003", category = "Wood" },
            new { name = "Shelf", category = "\t " },
            new { name = new string('x', 201), category = "Wood" },
            new { name = "Shelf", category = new string('x', 101) },
            new { name = "Shelf", category = "Wood", description = new string('x', 4001) },
            new { name = "Shelf", category = "Wood", description = "a\0b" },
            new { name = "Shelf", category = "Wood", status = 4 },
            new { name = "Shelf", category = "Wood", status = -1 },
            new { name = "Shelf", category = "Wood", userId = otherUserId },
            new { name = "Shelf", category = "Wood", createdAt = DateTimeOffset.UnixEpoch },
            new { name = "Shelf", category = "Wood", updatedAt = DateTimeOffset.UnixEpoch }
        ];

        foreach (var request in invalidRequests)
        {
            using var response = await caller.PostAsJsonAsync(Projects, request);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        foreach (var query in new[] { "status=4", "status=unknown", "category=%20%20", "category=", $"category={new string('x', 101)}" })
        {
            using var response = await caller.GetAsync($"{Projects}?{query}");
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        await using var db = fixture.OpenDb();
        Assert.False(await db.Projects.AnyAsync(p => p.UserId == userId || p.UserId == otherUserId));
    }

    [PostgreSqlFact]
    public async Task ListFiltersByOwnerStatusAndExactCategoryAndOrdersByTimestampThenId()
    {
        var (userId, client) = await fixture.CreateCallerAsync();
        using var caller = client;
        var (otherUserId, otherClient) = await fixture.CreateCallerAsync();
        using var other = otherClient;
        await using var db = fixture.OpenDb();
        var day = DateTimeOffset.UnixEpoch.AddDays(1);
        var first = NewProject(userId, "Wood", ProjectStatus.InProgress, day);
        var tiedHigherId = NewProject(userId, "Paint", ProjectStatus.Completed, day);
        var newest = NewProject(userId, "Wood", ProjectStatus.Completed, day.AddDays(1));
        var oldest = NewProject(userId, "wood", ProjectStatus.Completed, day.AddDays(-1));
        var foreign = NewProject(otherUserId, "Wood", ProjectStatus.Completed, day.AddDays(2));

        foreach (var project in new[] { first, tiedHigherId, newest, oldest, foreign })
        {
            db.Projects.Add(project);
            await db.SaveChangesAsync();
        }

        Assert.Equal(new[] { newest.Id, tiedHigherId.Id, first.Id, oldest.Id }, await IdsAsync(caller));
        Assert.Equal(new[] { newest.Id, tiedHigherId.Id, oldest.Id }, await IdsAsync(caller, "?status=3"));
        Assert.Equal(new[] { newest.Id, first.Id }, await IdsAsync(caller, "?category=%20Wood%20"));
        Assert.Equal(new[] { newest.Id }, await IdsAsync(caller, "?status=Completed&category=Wood"));
        Assert.Empty(await IdsAsync(caller, "?status=OnHold&category=Wood"));
    }

    [PostgreSqlFact]
    public async Task ListReturnsEmptyArrayForCallerWithoutProjects()
    {
        var (_, client) = await fixture.CreateCallerAsync();
        using var caller = client;
        using var response = await caller.GetAsync(Projects);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("[]", await response.Content.ReadAsStringAsync());
    }

    [PostgreSqlFact]
    public async Task PutAndPatchValidateAndPersistOnlyTheirIntendedFields()
    {
        var (userId, client) = await fixture.CreateCallerAsync();
        using var caller = client;
        var originalTime = DateTimeOffset.UnixEpoch.AddDays(1);
        var project = NewProject(userId, "Wood", ProjectStatus.NotStarted, originalTime);
        project.Description = "Original";
        await using (var db = fixture.OpenDb())
        {
            db.Projects.Add(project);
            await db.SaveChangesAsync();
        }

        var path = $"{Projects}/{project.Id}";
        using var missingPutStatus = await caller.PutAsJsonAsync(path, new { name = "New", category = "Paint" });
        Assert.Equal(HttpStatusCode.BadRequest, missingPutStatus.StatusCode);
        using var invalidPutStatus = await caller.PutAsJsonAsync(path, new { name = "New", category = "Paint", status = 9 });
        Assert.Equal(HttpStatusCode.BadRequest, invalidPutStatus.StatusCode);
        using var missingPatchStatus = await caller.PatchAsJsonAsync($"{path}/status", new { });
        Assert.Equal(HttpStatusCode.BadRequest, missingPatchStatus.StatusCode);
        using var invalidPatchStatus = await caller.PatchAsJsonAsync($"{path}/status", new { status = 9 });
        Assert.Equal(HttpStatusCode.BadRequest, invalidPatchStatus.StatusCode);
        using var extraPatchField = await caller.PatchAsJsonAsync($"{path}/status", new { status = 1, category = "Other" });
        Assert.Equal(HttpStatusCode.BadRequest, extraPatchField.StatusCode);
        var unchanged = (await caller.GetFromJsonAsync<ProjectDetailDto>(path))!;
        Assert.Equal("Test project", unchanged.Name);
        Assert.Equal(originalTime, unchanged.UpdatedAt);

        using var put = await caller.PutAsJsonAsync(path, new { name = " New ", category = " Paint ", status = 1 });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var replaced = (await put.Content.ReadFromJsonAsync<ProjectDetailDto>())!;
        Assert.Equal("New", replaced.Name);
        Assert.Equal("Paint", replaced.Category);
        Assert.Null(replaced.Description);
        Assert.Equal(ProjectStatus.InProgress, replaced.Status);
        Assert.Equal(originalTime, replaced.CreatedAt);
        Assert.True(replaced.UpdatedAt > originalTime);

        using var patch = await caller.PatchAsJsonAsync($"{path}/status", new { status = 3 });
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);
        var patched = (await patch.Content.ReadFromJsonAsync<ProjectDetailDto>())!;
        Assert.True(patched.UpdatedAt > replaced.UpdatedAt);
        Assert.Equal(replaced with { Status = ProjectStatus.Completed, UpdatedAt = patched.UpdatedAt }, patched);
        Assert.Equal(patched, await caller.GetFromJsonAsync<ProjectDetailDto>(path));
        await using var readDb = fixture.OpenDb();
        Assert.Equal(userId, (await readDb.Projects.SingleAsync(p => p.Id == project.Id)).UserId);
    }

    [PostgreSqlFact]
    public async Task MissingAndForeignIdsReturnNotFoundForAllItemOperations()
    {
        var (_, ownerClient) = await fixture.CreateCallerAsync();
        using var owner = ownerClient;
        var (_, otherClient) = await fixture.CreateCallerAsync();
        using var other = otherClient;

        using var created = await owner.PostAsJsonAsync(Projects, new { name = "Private", category = "Wood" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var original = (await created.Content.ReadFromJsonAsync<ProjectDetailDto>())!;
        foreach (var id in new[] { original.Id, int.MaxValue })
        {
            var path = $"{Projects}/{id}";
            using var get = await other.GetAsync(path);
            using var put = await other.PutAsJsonAsync(path, new { name = "Changed", category = "Paint", status = 1 });
            using var patch = await other.PatchAsJsonAsync($"{path}/status", new { status = 3 });
            using var delete = await other.DeleteAsync(path);
            Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, patch.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        }

        Assert.Equal(original, await owner.GetFromJsonAsync<ProjectDetailDto>($"{Projects}/{original.Id}"));
    }

    [PostgreSqlFact]
    public async Task DeleteCascadesThroughBothLinkPathsAndPreservesOtherProjects()
    {
        var (userId, client) = await fixture.CreateCallerAsync();
        using var caller = client;
        var target = NewProject(userId, "Wood", ProjectStatus.NotStarted, DateTimeOffset.UtcNow);
        var survivor = NewProject(userId, "Paint", ProjectStatus.NotStarted, DateTimeOffset.UtcNow);
        var step = new Step { Project = target, Title = "Measure", Position = 1 };
        var material = new Material { Project = target, Name = "Timber", Quantity = 1, EstimatedCost = 12 };
        var direct = new ResourceLink { Project = target, Label = "Plan", Url = "https://example.invalid/plan" };
        var indirect = new ResourceLink { Step = step, Label = "Guide", Url = "https://example.invalid/guide" };
        var survivingLink = new ResourceLink { Project = survivor, Label = "Other", Url = "https://example.invalid/other" };
        await using (var db = fixture.OpenDb())
        {
            db.AddRange(material, direct, indirect, survivingLink);
            await db.SaveChangesAsync();
        }

        var path = $"{Projects}/{target.Id}";
        using var deleted = await caller.DeleteAsync(path);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Empty(await deleted.Content.ReadAsStringAsync());
        using var get = await caller.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);

        await using var verification = fixture.OpenDb();
        Assert.Null(await verification.Projects.FindAsync(target.Id));
        Assert.Null(await verification.Steps.FindAsync(step.Id));
        Assert.Null(await verification.Materials.FindAsync(material.Id));
        Assert.Null(await verification.ResourceLinks.FindAsync(direct.Id));
        Assert.Null(await verification.ResourceLinks.FindAsync(indirect.Id));
        Assert.NotNull(await verification.Projects.FindAsync(survivor.Id));
        Assert.NotNull(await verification.ResourceLinks.FindAsync(survivingLink.Id));
    }

    private static Project NewProject(string userId, string category, ProjectStatus status, DateTimeOffset time) =>
        new()
        {
            UserId = userId,
            Name = "Test project",
            Category = category,
            Status = status,
            CreatedAt = time,
            UpdatedAt = time
        };

    private static async Task<int[]> IdsAsync(HttpClient caller, string query = "")
    {
        var projects = (await caller.GetFromJsonAsync<ProjectListDto[]>(Projects + query))!;
        return projects.Select(project => project.Id).ToArray();
    }
}
