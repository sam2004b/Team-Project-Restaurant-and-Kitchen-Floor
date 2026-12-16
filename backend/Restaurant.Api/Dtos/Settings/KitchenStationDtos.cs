namespace Restaurant.Api.Dtos.Settings;

public sealed record SaveKitchenStationRequest(
    string? Name
);

public sealed record KitchenStationView(
    int Id, 
    int RestaurantId,
    string Name, 
    bool IsActive
);
