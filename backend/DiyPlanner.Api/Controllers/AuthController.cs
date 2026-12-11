using DiyPlanner.Api.Dtos;
using DiyPlanner.Api.Models;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DiyPlanner.Api.Controllers;

[ApiController]
[Route("api/auth")]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class AuthController(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    IAntiforgery antiforgery) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("csrf")]
    public ActionResult<CsrfResponse> GetCsrf() =>
        new CsrfResponse(antiforgery.GetAndStoreTokens(HttpContext).RequestToken!);

    [AllowAnonymous]
    [HttpPost("register")]
    [EnableRateLimiting("credential-writes")]
    [RequestSizeLimit(4096)]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        var user = new ApplicationUser { UserName = request.UserName };
        IdentityResult result;
        try
        {
            result = await users.CreateAsync(user, request.Password);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "UserNameIndex" })
        {
            // The unique index also covers registration requests that race past Identity validation.
            return Conflict();
        }

        if (result.Succeeded)
        {
            return StatusCode(StatusCodes.Status201Created);
        }

        if (result.Errors.All(error => error.Code == nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            return Conflict();
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }

        return ValidationProblem(ModelState);
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [EnableRateLimiting("credential-writes")]
    [RequestSizeLimit(4096)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var result = await signIn.PasswordSignInAsync(
            request.UserName, request.Password, isPersistent: false, lockoutOnFailure: true);
        return result.Succeeded ? NoContent() : Unauthorized();
    }

    [HttpGet("me")]
    public ActionResult<CurrentUserResponse> Me() =>
        new CurrentUserResponse(users.GetUserId(User)!, User.Identity!.Name!);

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        var user = await users.GetUserAsync(User);
        if (user is null)
        {
            await signIn.SignOutAsync();
            return NoContent();
        }

        // Rotate the stamp before dropping the cookie so copied tickets are also invalidated.
        var result = await users.UpdateSecurityStampAsync(user);
        if (!result.Succeeded)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "The session could not be revoked. Retry logout.");
        }

        await signIn.SignOutAsync();
        return NoContent();
    }
}
