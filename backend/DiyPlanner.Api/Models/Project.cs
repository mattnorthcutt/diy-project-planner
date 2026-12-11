namespace DiyPlanner.Api.Models;

public class Project
{
    public int Id { get; set; }
    public required string UserId { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public required string Category { get; set; }
    public ProjectStatus Status { get; set; } = ProjectStatus.NotStarted;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public ICollection<Step> Steps { get; } = new List<Step>();
    public ICollection<Material> Materials { get; } = new List<Material>();
    public ICollection<ResourceLink> ResourceLinks { get; } = new List<ResourceLink>();
}
