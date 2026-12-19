namespace Restaurant.Api.Models;

/// <summary>Restaurant-specific kitchen destination for a shared menu dish.</summary>
public sealed class DishKitchenStationAssignment
{
    public int RestaurantId { get; set; }
    public int DishId { get; set; }
    public int KitchenStationId { get; set; }
    public RestaurantAccount Restaurant { get; set; } = null!;
    public Dish Dish { get; set; } = null!;
    public KitchenStation KitchenStation { get; set; } = null!;
}
