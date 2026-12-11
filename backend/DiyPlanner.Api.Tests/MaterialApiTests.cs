using System.Net;
using System.Net.Http.Json;
using DiyPlanner.Api.Dtos;
using Xunit;

namespace DiyPlanner.Api.Tests;

public sealed class MaterialApiTests(ProjectApiFixture fixture) : IClassFixture<ProjectApiFixture>
{
    [PostgreSqlFact]
    public async Task MaterialsRoundTripAndTotalsUseDecimalLineAmounts()
    {
        var (_, owner) = await fixture.CreateCallerAsync();
        var path = await CreateMaterialsPathAsync(owner);
        Assert.Equal(new MaterialTotalsDto(0m, 0m), await owner.GetFromJsonAsync<MaterialTotalsDto>(path + "/totals"));

        using var first = await owner.PostAsJsonAsync(path, new { name = "Wood", quantity = 2.25m, estimatedCost = 4.91m });
        using var second = await owner.PostAsJsonAsync(path, new { name = "Nails", quantity = 3, estimatedCost = 5.12m, actualCost = 6.06m });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(2, (await owner.GetFromJsonAsync<List<MaterialDto>>(path))!.Count);
        var location = first.Headers.Location!;
        var initial = (await owner.GetFromJsonAsync<MaterialDto>(location))!;
        Assert.Equal(2.25m, initial.Quantity);
        Assert.Null(initial.ActualCost);
        Assert.Equal(new MaterialTotalsDto(10.03m, 6.06m), await owner.GetFromJsonAsync<MaterialTotalsDto>(path + "/totals"));

        using var update = await owner.PutAsJsonAsync(location, new { name = "Oak", quantity = 1, estimatedCost = 4.91m, actualCost = 4.75m });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        using var purchased = await owner.PatchAsJsonAsync(location + "/purchase", new { isPurchased = true });
        Assert.Equal(HttpStatusCode.OK, purchased.StatusCode);
        Assert.True((await purchased.Content.ReadFromJsonAsync<MaterialDto>())!.IsPurchased);
        Assert.Equal(new MaterialTotalsDto(10.03m, 10.81m), await owner.GetFromJsonAsync<MaterialTotalsDto>(path + "/totals"));
        using var deleted = await owner.DeleteAsync(location);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(new MaterialTotalsDto(5.12m, 6.06m), await owner.GetFromJsonAsync<MaterialTotalsDto>(path + "/totals"));
    }

    [PostgreSqlFact]
    public async Task InvalidAmountsAndInaccessibleParentsAreRejected()
    {
        var (_, owner) = await fixture.CreateCallerAsync();
        var (_, stranger) = await fixture.CreateCallerAsync();
        var path = await CreateMaterialsPathAsync(owner);
        var wrongPath = await CreateMaterialsPathAsync(owner);
        foreach (var request in new object[]
        {
            new { name = "Wood", quantity = 0, estimatedCost = 2 },
            new { name = "Wood", quantity = 1.001m, estimatedCost = 2 },
            new { name = "Wood", quantity = 100000000m, estimatedCost = 2 },
            new { name = "Wood", quantity = 1, estimatedCost = 10000000000m },
            new { name = "Wood", quantity = 1, estimatedCost = -1 },
            new { name = "Wood", quantity = 1, estimatedCost = 2, actualCost = 2.005m },
            new { name = "Wood", quantity = 1 },
            new { name = "Wood", quantity = 1, estimatedCost = 0, projectId = 3 }
        })
        {
            using var invalid = await owner.PostAsJsonAsync(path, request);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        var valid = new { name = "Wood", quantity = 1, estimatedCost = 0 };
        using var missing = await owner.PostAsJsonAsync("/api/projects/0/materials", valid);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var created = await owner.PostAsJsonAsync(path, valid);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var item = (await created.Content.ReadFromJsonAsync<MaterialDto>())!;
        using var wrongParent = await owner.PutAsJsonAsync(wrongPath + "/" + item.Id, valid);
        Assert.Equal(HttpStatusCode.NotFound, wrongParent.StatusCode);
        using var foreignTotals = await stranger.GetAsync(path + "/totals");
        Assert.Equal(HttpStatusCode.NotFound, foreignTotals.StatusCode);
        using var foreign = await stranger.DeleteAsync(created.Headers.Location);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
    }

    private static async Task<string> CreateMaterialsPathAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/projects", new { name = "Bench", category = "Wood" });
        response.EnsureSuccessStatusCode();
        return response.Headers.Location!.AbsolutePath + "/materials";
    }
}
