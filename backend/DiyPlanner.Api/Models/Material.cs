namespace DiyPlanner.Api.Models;

public class Material
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public required string Name { get; set; }
    public decimal Quantity { get; set; }
    public decimal EstimatedCost { get; set; }
    public decimal? ActualCost { get; set; }
    public bool IsPurchased { get; set; }

    public Project Project { get; set; } = null!;
}
