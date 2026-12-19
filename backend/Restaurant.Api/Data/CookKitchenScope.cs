using Restaurant.Api.Models;

namespace Restaurant.Api.Data;

/// <summary>Database-side visibility derived from the cook's current persisted assignment.</summary>
public static class CookKitchenScope
{
    public static IQueryable<RestaurantOrderItem> CookVisibleItems(
        this RestaurantDbContext db, int restaurantId, int membershipId)
    {
        // Join current US-24 dish destinations to the current cook assignment.
        // Missing/disabled assignments and non-chef/revoked memberships fail closed.
        var visibleDishes = from cook in db.CookStationAssignments
            join dish in db.DishKitchenStationAssignments
                on new { cook.RestaurantId, cook.KitchenStationId }
                equals new { dish.RestaurantId, dish.KitchenStationId }
            where cook.RestaurantId == restaurantId && cook.StaffMembershipId == membershipId
                && cook.StaffMembership.Role == StaffRoleNames.Chef
                && cook.StaffMembership.Status == MembershipStatus.Active
                && cook.KitchenStation.IsActive
            select dish.DishId;

        return db.OrderItems.Where(i => i.Order.RestaurantId == restaurantId
            && i.KitchenSubmissionId != null && visibleDishes.Contains(i.DishId));
    }
}
