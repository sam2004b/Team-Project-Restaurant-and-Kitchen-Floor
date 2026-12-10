using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Restaurant.Api.Data;
using Restaurant.Api.Models;

namespace Restaurant.Api.Tests;

// Run against a dedicated PostgreSQL database with all migrations applied.
public sealed class ReservationPostgresFactAttribute : FactAttribute
{
    public ReservationPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("RESERVATION_TEST_DB")))
            Skip = "Set RESERVATION_TEST_DB to a migrated dedicated PostgreSQL test database.";
    }
}

public sealed class ReservationIntegrationTests
{
    private static readonly DateTime Start = new(2026, 12, 4, 18, 0, 0, DateTimeKind.Utc);

    [ReservationPostgresFact]
    public async Task BookOverlapMoveCancelAndOccupancy()
    {
        var options = new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("RESERVATION_TEST_DB")!).Options;
        await using var db = new RestaurantDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var restaurant = new RestaurantAccount { Name = Guid.NewGuid().ToString(), Address = "Test address" };
        var other = new RestaurantAccount { Name = Guid.NewGuid().ToString(), Address = "Test address" };
        db.Restaurants.AddRange(restaurant, other);
        await db.SaveChangesAsync();
        var first = new DiningTable { RestaurantId = restaurant.Id, TableNumber = 1, SeatCount = 4 };
        var second = new DiningTable { RestaurantId = restaurant.Id, TableNumber = 2, SeatCount = 4 };
        db.DiningTables.AddRange(first, second,
            new DiningTable { RestaurantId = restaurant.Id, TableNumber = 3, SeatCount = 2 },
            new DiningTable { RestaurantId = restaurant.Id, TableNumber = 4, SeatCount = 6, IsActive = false },
            new DiningTable { RestaurantId = other.Id, TableNumber = 1, SeatCount = 4 });
        await db.SaveChangesAsync();
        Task<int[]> Available(DateTime start, DateTime end) => db.AvailableTables(restaurant.Id, start, end, 4)
            .Select(t => t.Id).ToArrayAsync();
        Assert.Equal(new[] { first.Id, second.Id }, await Available(Start, Start.AddHours(1)));
        var reservation = new Reservation { RestaurantId = restaurant.Id, DiningTableId = first.Id,
            StartsAtUtc = Start, EndsAtUtc = Start.AddHours(1), PartySize = 4 };
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync();
        Assert.Equal(new[] { second.Id }, await Available(Start, Start.AddHours(1)));
        Assert.Equal(new[] { first.Id, second.Id }, await Available(Start.AddHours(1), Start.AddHours(2)));

        var overlapping = new Reservation { RestaurantId = restaurant.Id, DiningTableId = first.Id,
            StartsAtUtc = Start.AddMinutes(30), EndsAtUtc = Start.AddHours(2), PartySize = 2 };
        db.Reservations.Add(overlapping);
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal("23P01", Assert.IsType<PostgresException>(error.InnerException).SqlState);
        db.Entry(overlapping).State = EntityState.Detached;
        reservation.DiningTableId = second.Id;
        await db.SaveChangesAsync();
        Assert.Equal(new[] { first.Id }, await Available(Start, Start.AddHours(1)));
        reservation.Status = ReservationStates.Cancelled;
        await db.SaveChangesAsync();
        Assert.Equal(new[] { first.Id, second.Id }, await Available(Start, Start.AddHours(1)));
        db.ChangeTracker.Clear();
        var saved = await db.Reservations.SingleAsync(r => r.Id == reservation.Id);
        Assert.Equal(second.Id, saved.DiningTableId);
        Assert.Equal(ReservationStates.Cancelled, saved.Status);

        var user = new IdentityUser { Id = Guid.NewGuid().ToString() };
        db.Users.Add(user);
        var membership = new StaffMembership { RestaurantId = restaurant.Id, UserId = user.Id };
        db.StaffMemberships.Add(membership);
        await db.SaveChangesAsync();
        var order = new RestaurantOrder { RestaurantId = restaurant.Id, DiningTableId = first.Id,
            CreatedByStaffMembershipId = membership.Id };
        db.Orders.AddRange(order, new RestaurantOrder { RestaurantId = restaurant.Id,
            CreatedByStaffMembershipId = membership.Id, OrderType = RestaurantOrderTypes.Takeaway });
        await db.SaveChangesAsync();
        Assert.Equal(new[] { second.Id }, await Available(Start, Start.AddHours(1)));
        order.Status = RestaurantOrderStates.Cancelled;
        await db.SaveChangesAsync();
        Assert.Equal(new[] { first.Id, second.Id }, await Available(Start, Start.AddHours(1)));
        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task AvailabilityQueryFiltersReservationsCapacityAndRestaurant()
    {
        var options = new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new RestaurantDbContext(options);
        db.DiningTables.AddRange(new DiningTable { Id = 1, RestaurantId = 1, TableNumber = 1, SeatCount = 4 },
            new DiningTable { Id = 2, RestaurantId = 1, TableNumber = 2, SeatCount = 6 },
            new DiningTable { Id = 3, RestaurantId = 1, TableNumber = 3, SeatCount = 2 },
            new DiningTable { Id = 4, RestaurantId = 2, TableNumber = 1, SeatCount = 4 });
        db.Reservations.Add(new Reservation { RestaurantId = 1, DiningTableId = 1, PartySize = 4,
            StartsAtUtc = Start, EndsAtUtc = Start.AddHours(1) });
        await db.SaveChangesAsync();
        Assert.Equal(new[] { 2 }, await db.AvailableTables(1, Start, Start.AddHours(1), 4).Select(t => t.Id).ToArrayAsync());
        Assert.Equal(new[] { 1, 2 }, await db.AvailableTables(1, Start.AddHours(1), Start.AddHours(2), 4).Select(t => t.Id).ToArrayAsync());
    }
}
