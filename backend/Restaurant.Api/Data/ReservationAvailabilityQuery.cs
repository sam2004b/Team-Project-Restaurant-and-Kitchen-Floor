using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Models;

namespace Restaurant.Api.Data;

/// <summary>Composable persistence query; authorization and booking commands belong to T02.</summary>
public static class ReservationAvailabilityQuery
{
    public static IQueryable<DiningTable> AvailableTables(
        this RestaurantDbContext db, int restaurantId,
        DateTime startsAtUtc, DateTime endsAtUtc, int partySize)
    {
        if (restaurantId <= 0 || partySize <= 0)
            throw new ArgumentOutOfRangeException(nameof(partySize), "Positive restaurant and party size required.");
        if (startsAtUtc.Kind != DateTimeKind.Utc || endsAtUtc.Kind != DateTimeKind.Utc || endsAtUtc <= startsAtUtc)
            throw new ArgumentException("A positive UTC reservation interval is required.");

        return db.DiningTables.AsNoTracking()
            .Where(t => t.RestaurantId == restaurantId && t.IsActive && t.SeatCount >= partySize)
            .Where(t => !db.Reservations.Any(r => r.RestaurantId == restaurantId &&
                r.DiningTableId == t.Id && r.Status == ReservationStates.Confirmed &&
                r.StartsAtUtc < endsAtUtc && startsAtUtc < r.EndsAtUtc))
            .Where(t => !db.Orders.Any(o => o.RestaurantId == restaurantId &&
                o.DiningTableId == t.Id &&
                (o.Status == RestaurantOrderStates.Open || o.Status == RestaurantOrderStates.Sent)))
            .OrderBy(t => t.SeatCount).ThenBy(t => t.TableNumber).ThenBy(t => t.Id);
    }
}
