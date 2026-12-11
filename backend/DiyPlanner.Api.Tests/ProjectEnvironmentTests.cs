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
    public async Task ProductionKeepsHealthPublicAndRequiresAuthenticationForPlanning(string route)
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(
            builder => builder.UseEnvironment("Production"));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

        using var health = await client.GetAsync("/health");
        using var projects = await client.GetAsync(route);
        using var write = await client.PostAsync(route, null);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, projects.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, write.StatusCode);
        Assert.Null(projects.Headers.Location);
        Assert.Null(write.Headers.Location);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task LegacyIdentityHeaderCannotAuthenticate(string environment)
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(
            builder => builder.UseEnvironment(environment));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        client.DefaultRequestHeaders.Add("X-Test-Project-User", "d7314623-67c1-4b15-9874-b9cfc75d795a");
        using var auth = await client.GetAsync("/api/auth/me");
        using var projects = await client.GetAsync("/api/projects");
        Assert.Equal(HttpStatusCode.Unauthorized, auth.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, projects.StatusCode);
    }
}
