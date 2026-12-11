using System.Net;
using System.Net.Http.Json;
using DiyPlanner.Api.Dtos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DiyPlanner.Api.Tests;

public sealed class AuthApiTests(ProjectApiFixture fixture) : IClassFixture<ProjectApiFixture>
{
    [PostgreSqlFact]
    public async Task RegistrationHashesPasswordAndDoesNotAutomaticallySignIn()
    {
        using var client = fixture.CreateClient();
        await ProjectApiFixture.RefreshCsrfAsync(client);
        var credentials = NewCredentials();

        using var registration = await client.PostAsJsonAsync("/api/auth/register", credentials);
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        Assert.False(registration.Headers.Contains("Set-Cookie"));
        using var me = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);

        await using var db = fixture.OpenDb();
        var account = await db.Users.SingleAsync(user => user.UserName == credentials.UserName);
        Assert.False(string.IsNullOrWhiteSpace(account.PasswordHash));
        Assert.NotEqual(credentials.Password, account.PasswordHash);
        Assert.Null(account.Email);
    }

    [PostgreSqlFact]
    public async Task RegistrationRejectsInvalidCredentialsAndCaseInsensitiveDuplicates()
    {
        using var client = fixture.CreateClient();
        await ProjectApiFixture.RefreshCsrfAsync(client);
        using var invalid = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest { UserName = "invalid handle", Password = "short" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var credentials = NewCredentials();
        using var first = await client.PostAsJsonAsync("/api/auth/register", credentials);
        using var duplicate = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            UserName = credentials.UserName.ToUpperInvariant(),
            Password = "a different integration passphrase"
        });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        using var login = await client.PostAsJsonAsync("/api/auth/login", credentials);
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
    }

    [PostgreSqlFact]
    public async Task ConcurrentRegistrationCreatesJustOneAccount()
    {
        using var first = fixture.CreateClient();
        using var second = fixture.CreateClient();
        await ProjectApiFixture.RefreshCsrfAsync(first);
        await ProjectApiFixture.RefreshCsrfAsync(second);
        var credentials = NewCredentials();

        var responses = await Task.WhenAll(
            first.PostAsJsonAsync("/api/auth/register", credentials),
            second.PostAsJsonAsync("/api/auth/register", credentials));
        using var firstResponse = responses[0];
        using var secondResponse = responses[1];
        Assert.Contains(HttpStatusCode.Created, responses.Select(response => response.StatusCode));
        Assert.Contains(HttpStatusCode.Conflict, responses.Select(response => response.StatusCode));
        await using var db = fixture.OpenDb();
        Assert.Equal(1, await db.Users.CountAsync(user => user.UserName == credentials.UserName));
    }

    [PostgreSqlFact]
    public async Task LoginSetsSecureCookieAndMeReturnsOnlyTheCaller()
    {
        using var client = fixture.CreateClient();
        await ProjectApiFixture.RefreshCsrfAsync(client);
        var credentials = NewCredentials();
        using var registration = await client.PostAsJsonAsync("/api/auth/register", credentials);
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        using var login = await client.PostAsJsonAsync("/api/auth/login", credentials);
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        var cookie = SessionCookie(login);
        Assert.Contains("; secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("; httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("; samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("; path=/", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("; domain=", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("; expires=", cookie, StringComparison.OrdinalIgnoreCase);
        var ticket = fixture.ReadSessionTicket(cookie.Split(';')[0].Split('=', 2)[1]);
        Assert.NotNull(ticket);
        Assert.Equal(TimeSpan.FromHours(1), ticket.Properties.ExpiresUtc - ticket.Properties.IssuedUtc);

        using var me = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.True(me.Headers.CacheControl?.NoStore);
        var user = await me.Content.ReadFromJsonAsync<CurrentUserResponse>();
        Assert.NotNull(user);
        Assert.False(string.IsNullOrWhiteSpace(user.Id));
        Assert.Equal(credentials.UserName, user.UserName);
    }

    [PostgreSqlFact]
    public async Task InvalidCredentialsAreGenericAndRepeatFailuresLockTheAccount()
    {
        using var client = fixture.CreateClient();
        await ProjectApiFixture.RefreshCsrfAsync(client);
        var credentials = NewCredentials();
        using var registration = await client.PostAsJsonAsync("/api/auth/register", credentials);
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);

        using var unknown = await client.PostAsJsonAsync("/api/auth/login", NewCredentials());
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        var expected = await unknown.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(expected);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var rejected = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
            {
                UserName = credentials.UserName,
                Password = "incorrect passphrase"
            });
            Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
            var error = await rejected.Content.ReadFromJsonAsync<ProblemDetails>();
            Assert.Equal(expected.Title, error?.Title);
            Assert.Equal(expected.Type, error?.Type);
            Assert.False(rejected.Headers.Contains("Set-Cookie"));
        }

        using var locked = await client.PostAsJsonAsync("/api/auth/login", credentials);
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
        var lockedError = await locked.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(expected.Title, lockedError?.Title);
        Assert.Equal(expected.Type, lockedError?.Type);
    }

    [PostgreSqlFact]
    public async Task CsrfTokensAreRequiredForAuthAndPlanningAndBoundToTheCurrentIdentity()
    {
        using var client = fixture.CreateClient();
        var credentials = NewCredentials();
        using var noCsrfRegister = await client.PostAsJsonAsync("/api/auth/register", credentials);
        using var noCsrfLogin = await client.PostAsJsonAsync("/api/auth/login", credentials);
        Assert.Equal(HttpStatusCode.BadRequest, noCsrfRegister.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noCsrfLogin.StatusCode);

        await ProjectApiFixture.RefreshCsrfAsync(client);
        using var registration = await client.PostAsJsonAsync("/api/auth/register", credentials);
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        using var login = await client.PostAsJsonAsync("/api/auth/login", credentials);
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);

        var project = new { name = "CSRF protected", category = "Test" };
        using var staleToken = await client.PostAsJsonAsync("/api/projects", project);
        Assert.Equal(HttpStatusCode.BadRequest, staleToken.StatusCode);
        client.DefaultRequestHeaders.Remove(ProjectApiFixture.CsrfHeader);
        using var missingToken = await client.PostAsJsonAsync("/api/projects", project);
        using var noCsrfLogout = await client.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.BadRequest, missingToken.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noCsrfLogout.StatusCode);

        await ProjectApiFixture.RefreshCsrfAsync(client);
        using var valid = await client.PostAsJsonAsync("/api/projects", project);
        Assert.Equal(HttpStatusCode.Created, valid.StatusCode);
    }

    [PostgreSqlFact]
    public async Task CsrfResponseUsesAHostCookieAndDoesNotAllowOtherOrigins()
    {
        using var client = fixture.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/csrf");
        request.Headers.Add("Origin", "https://other.example");
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith("__Host-DiyPlannerCsrf=", cookie);
        Assert.Contains("; secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("; httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("; samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [PostgreSqlFact]
    public async Task LogoutRejectsReplayOfThePreLogoutCookie()
    {
        using var client = fixture.CreateClient();
        await ProjectApiFixture.RefreshCsrfAsync(client);
        var credentials = NewCredentials();
        using var register = await client.PostAsJsonAsync("/api/auth/register", credentials);
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        using var login = await client.PostAsJsonAsync("/api/auth/login", credentials);
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);

        using var replay = fixture.CreateClient(handleCookies: false);
        replay.DefaultRequestHeaders.Add("Cookie", SessionCookie(login).Split(';')[0]);
        using var before = await replay.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        await ProjectApiFixture.RefreshCsrfAsync(client);
        using var logout = await client.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        using var browser = await client.GetAsync("/api/auth/me");
        using var oldCookie = await replay.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, browser.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, oldCookie.StatusCode);
    }

    private static RegisterRequest NewCredentials() => new()
    {
        UserName = Guid.NewGuid().ToString("N"),
        Password = ProjectApiFixture.TestPassword
    };

    private static string SessionCookie(HttpResponseMessage response) =>
        Assert.Single(response.Headers.GetValues("Set-Cookie"),
            cookie => cookie.StartsWith("__Host-DiyPlannerSession=", StringComparison.Ordinal));
}
