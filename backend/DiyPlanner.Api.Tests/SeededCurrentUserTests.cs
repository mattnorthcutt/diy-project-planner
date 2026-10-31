using DiyPlanner.Api.Data;
using DiyPlanner.Api.Services;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace DiyPlanner.Api.Tests;

public class SeededCurrentUserTests
{
    [Fact]
    public void DevelopmentResolvesTheSeededUserId()
    {
        ICurrentUser user = new SeededCurrentUser(new TestEnvironment("Development"));

        Assert.Equal(SeedData.DefaultUserId, user.UserId);
        Assert.True(Guid.TryParse(user.UserId, out _));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    [InlineData("Testing")]
    public void SeededCurrentUserRejectsNonDevelopmentEnvironments(string environment)
    {
        Assert.Throws<InvalidOperationException>(() =>
            new SeededCurrentUser(new TestEnvironment(environment)));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void SeederRejectsNonDevelopmentBeforeAccessingIdentity(string environment)
    {
        Assert.Throws<InvalidOperationException>(() =>
            new SeedData(null!, new TestEnvironment(environment)));
    }

    private sealed class TestEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "DiyPlanner.Api.Tests";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
