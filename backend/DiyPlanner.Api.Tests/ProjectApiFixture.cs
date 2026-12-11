using System.Net;
using System.Net.Http.Json;
using DiyPlanner.Api.Data;
using DiyPlanner.Api.Dtos;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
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
    internal const string TestPassword = "an example integration passphrase";
    internal const string CsrfHeader = "X-CSRF-TOKEN";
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
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
        });
    }

    internal AppDbContext OpenDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString!).Options);

    internal HttpClient CreateClient(bool handleCookies = true) =>
        factory!.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = handleCookies
        });

    internal AuthenticationTicket? ReadSessionTicket(string protectedTicket) =>
        factory!.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme).TicketDataFormat.Unprotect(protectedTicket);

    internal static async Task RefreshCsrfAsync(HttpClient client)
    {
        var token = await client.GetFromJsonAsync<CsrfResponse>("/api/auth/csrf");
        Assert.NotNull(token);
        client.DefaultRequestHeaders.Remove(CsrfHeader);
        client.DefaultRequestHeaders.Add(CsrfHeader, token.RequestToken);
    }

    internal async Task<(string UserId, HttpClient Client)> CreateCallerAsync()
    {
        var client = CreateClient();
        await RefreshCsrfAsync(client);
        var credentials = new { UserName = Guid.NewGuid().ToString("N"), Password = TestPassword };
        using var register = await client.PostAsJsonAsync("/api/auth/register", credentials);
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        using var login = await client.PostAsJsonAsync("/api/auth/login", credentials);
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        var user = await client.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me");
        Assert.NotNull(user);
        await RefreshCsrfAsync(client);
        return (user.Id, client);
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

}
