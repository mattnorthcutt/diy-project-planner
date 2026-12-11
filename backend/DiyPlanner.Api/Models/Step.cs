namespace DiyPlanner.Api.Models;

public class Step
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public int Position { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public bool IsCompleted { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public Project Project { get; set; } = null!;
    public ICollection<ResourceLink> ResourceLinks { get; } = new List<ResourceLink>();
}
