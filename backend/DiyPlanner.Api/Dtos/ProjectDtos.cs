using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using DiyPlanner.Api.Models;

namespace DiyPlanner.Api.Dtos;

public sealed record ProjectListDto(
    int Id, string Name, string Category, ProjectStatus Status,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record ProjectDetailDto(
    int Id, string Name, string? Description, string Category, ProjectStatus Status,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record ProjectSummaryDto(
    ProjectDetailDto Project, StepProgressDto StepProgress, MaterialTotalsDto MaterialTotals);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateProjectDto
{
    [Required, StringLength(200), RegularExpression(@"[^\x00]*")]
    public string Name { get; init; } = null!;

    [StringLength(4000), RegularExpression(@"[^\x00]*")]
    public string? Description { get; init; }

    [Required, StringLength(100), RegularExpression(@"[^\x00]*")]
    public string Category { get; init; } = null!;

    [EnumDataType(typeof(ProjectStatus))]
    public ProjectStatus Status { get; init; } = ProjectStatus.NotStarted;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class UpdateProjectDto
{
    [Required, StringLength(200), RegularExpression(@"[^\x00]*")]
    public string Name { get; init; } = null!;

    [StringLength(4000), RegularExpression(@"[^\x00]*")]
    public string? Description { get; init; }

    [Required, StringLength(100), RegularExpression(@"[^\x00]*")]
    public string Category { get; init; } = null!;

    [Required, EnumDataType(typeof(ProjectStatus))]
    public ProjectStatus? Status { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class UpdateProjectStatusDto
{
    [Required, EnumDataType(typeof(ProjectStatus))]
    public ProjectStatus? Status { get; init; }
}

public sealed class ProjectQueryDto : IValidatableObject
{
    [EnumDataType(typeof(ProjectStatus))]
    public ProjectStatus? Status { get; set; }

    [DisplayFormat(ConvertEmptyStringToNull = false)]
    [StringLength(100), RegularExpression(@"[^\x00]*")]
    public string? Category { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Category is not null && string.IsNullOrWhiteSpace(Category))
        {
            yield return new ValidationResult("Category cannot be blank.", [nameof(Category)]);
        }
    }
}
