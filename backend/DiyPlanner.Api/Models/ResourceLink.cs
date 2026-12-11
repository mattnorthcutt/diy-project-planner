namespace DiyPlanner.Api.Models;

public class ResourceLink
{
    public int Id { get; set; }
    public int? ProjectId { get; set; }
    public int? StepId { get; set; }
    public required string Label { get; set; }
    public required string Url { get; set; }

    public Project? Project { get; set; }
    public Step? Step { get; set; }
}
