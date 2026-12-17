namespace Restaurant.Api.Dtos.Settings;

public sealed record AssignDishKitchenStationRequest(int KitchenStationId);

public sealed record DishKitchenStationAssignmentView(
    int RestaurantId,
    int DishId,
    int KitchenStationId,
    string StationName);
