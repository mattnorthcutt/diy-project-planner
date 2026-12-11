using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace DiyPlanner.Api.Dtos;

public sealed record ResourceLinkDto(int Id, int? ProjectId, int? StepId, string Label, string Url);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class SaveResourceLinkDto : IValidatableObject
{
    [Required, StringLength(200), RegularExpression(@"[^\x00]*")]
    public string Label { get; init; } = null!;

    [Required, StringLength(2048)]
    public string Url { get; init; } = null!;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Uri.TryCreate(Url, UriKind.Absolute, out var uri) ||
            !uri.IsWellFormedOriginalString() || string.IsNullOrEmpty(uri.Host) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            yield return new ValidationResult("Use a well-formed absolute HTTP or HTTPS URL.", [nameof(Url)]);
        }
    }
}
