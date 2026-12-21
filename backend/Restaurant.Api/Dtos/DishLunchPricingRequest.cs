namespace Restaurant.Api.Dtos;

/// <summary>
/// Optional lunch-price rule. Set all properties to null to clear the rule.
/// Weekdays use ISO numbering: Monday=1 through Sunday=7.
/// Times are local to the restaurant configured for the menu.
/// </summary>
public sealed class DishLunchPricingRequest
{
    public decimal? LunchPrice { get; set; }
    public TimeOnly? LunchStartTime { get; set; }
    public TimeOnly? LunchEndTime { get; set; }
    public int[]? LunchDays { get; set; }
}

public sealed record DishLunchPricingResponse(
    int DishId,
    decimal? LunchPrice,
    TimeOnly? LunchStartTime,
    TimeOnly? LunchEndTime,
    IReadOnlyList<int>? LunchDays);
