using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace DiyPlanner.Api.Tests;

public sealed class ProjectEnvironmentTests
{
    [Fact]
    public async Task ProductionKeepsHealthAvailableButProjectRoutesUnavailable()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(
            builder => builder.UseEnvironment("Production"));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        using var health = await client.GetAsync("/health");
        using var projects = await client.GetAsync("/api/projects");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, projects.StatusCode);
    }
}
