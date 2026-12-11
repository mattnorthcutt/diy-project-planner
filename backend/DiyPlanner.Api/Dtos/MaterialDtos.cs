using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace DiyPlanner.Api.Dtos;

public sealed record MaterialDto(int Id, int ProjectId, string Name, decimal Quantity, decimal EstimatedCost, decimal? ActualCost, bool IsPurchased);
public sealed record MaterialTotalsDto(decimal EstimatedTotal, decimal ActualTotal);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class SaveMaterialDto : IValidatableObject
{
    [Required, StringLength(200), RegularExpression(@"[^\x00]*")]
    public string Name { get; init; } = null!;

    [Required]
    public decimal? Quantity { get; init; }

    [Required]
    public decimal? EstimatedCost { get; init; }

    public decimal? ActualCost { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Quantity is { } quantity && !Fits(quantity, 0.01m, 99999999.99m))
            yield return new ValidationResult("Quantity is outside numeric(10,2) bounds or has excess precision.", [nameof(Quantity)]);
        if (EstimatedCost is { } estimate && !Fits(estimate, 0m, 9999999999.99m))
            yield return new ValidationResult("Estimated cost is outside numeric(12,2) bounds or has excess precision.", [nameof(EstimatedCost)]);
        if (ActualCost is { } actual && !Fits(actual, 0m, 9999999999.99m))
            yield return new ValidationResult("Actual cost is outside numeric(12,2) bounds or has excess precision.", [nameof(ActualCost)]);
    }

    private static bool Fits(decimal value, decimal minimum, decimal maximum) =>
        value >= minimum && value <= maximum && decimal.Round(value, 2) == value;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class UpdateMaterialStatusDto
{
    [Required]
    public bool? IsPurchased { get; init; }
}
