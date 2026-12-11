using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace DiyPlanner.Api.Tests;

public sealed class ProjectEnvironmentTests
{
    [Theory]
    [InlineData("/api/projects")]
    [InlineData("/api/projects/1/summary")]
    [InlineData("/api/projects/1/steps")]
    [InlineData("/api/projects/1/steps/progress")]
    [InlineData("/api/projects/1/materials")]
    [InlineData("/api/projects/1/materials/totals")]
    [InlineData("/api/projects/1/resource-links")]
    [InlineData("/api/projects/1/steps/1/resource-links")]
    public async Task ProductionKeepsHealthAvailableButProjectRoutesUnavailable(string route)
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(
            builder => builder.UseEnvironment("Production"));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        using var health = await client.GetAsync("/health");
        using var projects = await client.GetAsync(route);
        using var write = await client.PostAsync(route, null);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, projects.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, write.StatusCode);
    }
}
