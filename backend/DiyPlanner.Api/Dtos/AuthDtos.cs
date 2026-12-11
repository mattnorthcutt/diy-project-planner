using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace DiyPlanner.Api.Dtos;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class RegisterRequest
{
    [Required, StringLength(64, MinimumLength = 3), RegularExpression("[A-Za-z0-9_.-]+")]
    public string UserName { get; init; } = null!;

    [Required, StringLength(128, MinimumLength = 15)]
    public string Password { get; init; } = null!;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class LoginRequest
{
    [Required, StringLength(64, MinimumLength = 3), RegularExpression("[A-Za-z0-9_.-]+")]
    public string UserName { get; init; } = null!;

    [Required, StringLength(128)]
    public string Password { get; init; } = null!;
}

public sealed record CurrentUserResponse(string Id, string UserName);
public sealed record CsrfResponse(string RequestToken);
