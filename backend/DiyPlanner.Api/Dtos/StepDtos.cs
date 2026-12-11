using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace DiyPlanner.Api.Dtos;

public sealed record StepDto(int Id, int ProjectId, int Position, string Title, string? Description, bool IsCompleted, DateTimeOffset CreatedAt);
public sealed record StepProgressDto(int Completed, int Total);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class SaveStepDto
{
    [Required, StringLength(200), RegularExpression(@"[^\x00]*")]
    public string Title { get; init; } = null!;

    [StringLength(4000), RegularExpression(@"[^\x00]*")]
    public string? Description { get; init; }

    [Range(1, int.MaxValue)]
    public int Position { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class UpdateStepStatusDto
{
    [Required]
    public bool? IsCompleted { get; init; }
}
