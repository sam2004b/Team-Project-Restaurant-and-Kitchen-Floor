namespace Restaurant.Api.Dtos.Settings;

public sealed record AssignCookStationRequest(
    int KitchenStationId
);
public sealed record CookStationView(
    int RestaurantId, 
    int StaffMembershipId,
    int KitchenStationId, 
    string StationName,
    bool IsActive
);
