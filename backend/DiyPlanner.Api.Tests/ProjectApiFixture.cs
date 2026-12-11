using DiyPlanner.Api.Data;
using DiyPlanner.Api.Models;
using DiyPlanner.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Xunit;

namespace DiyPlanner.Api.Tests;

internal sealed class PostgreSqlFactAttribute : FactAttribute
{
    public PostgreSqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(ProjectApiFixture.ServerConnection))
        {
            Skip = $"Set {ProjectApiFixture.ConnectionVariable} to a disposable PostgreSQL server.";
        }
    }
}

public sealed class ProjectApiFixture : IAsyncLifetime
{
    internal const string ConnectionVariable = "DIYPLANNER_TEST_POSTGRES";
    private const string UserHeader = "X-Test-Project-User";
    internal static string? ServerConnection => Environment.GetEnvironmentVariable(ConnectionVariable);

    private string? connectionString;
    private WebApplicationFactory<Program>? factory;

    public async Task InitializeAsync()
    {
        if (string.IsNullOrWhiteSpace(ServerConnection))
        {
            return;
        }

        // Always choose a fresh database. The supplied database name is never used.
        connectionString = new NpgsqlConnectionStringBuilder(ServerConnection)
        {
            Database = $"diyplanner_test_{Guid.NewGuid():N}",
            Pooling = false
        }.ConnectionString;

        await using var db = OpenDb();
        await db.Database.MigrateAsync();

        factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
            builder.ConfigureTestServices(services =>
            {
                services.AddHttpContextAccessor();
                services.RemoveAll<ICurrentUser>();
                services.AddScoped<ICurrentUser, RequestCurrentUser>();
            });
        });
    }

    internal AppDbContext OpenDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString!).Options);

    internal async Task<(string UserId, HttpClient Client)> CreateCallerAsync()
    {
        var userId = Guid.NewGuid().ToString("N");
        await using var db = OpenDb();
        db.Users.Add(new ApplicationUser { Id = userId, UserName = userId });
        await db.SaveChangesAsync();

        var client = factory!.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        client.DefaultRequestHeaders.Add(UserHeader, userId);
        return (userId, client);
    }

    public async Task DisposeAsync()
    {
        if (factory is not null)
        {
            await factory.DisposeAsync();
        }

        if (connectionString is not null)
        {
            await using var db = OpenDb();
            await db.Database.EnsureDeletedAsync();
        }
    }

    private sealed class RequestCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
    {
        public string UserId => accessor.HttpContext!.Request.Headers[UserHeader].Single()!;
    }
}
