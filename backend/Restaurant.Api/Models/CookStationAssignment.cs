namespace Restaurant.Api.Models;

/// <summary>One current kitchen station per restaurant staff membership.</summary>
public sealed class CookStationAssignment
{
    public int RestaurantId { get; set; }
    public int StaffMembershipId { get; set; }
    public int KitchenStationId { get; set; }
    public StaffMembership StaffMembership { get; set; } = null!;
    public KitchenStation KitchenStation { get; set; } = null!;
}
