using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Data;
using Restaurant.Api.Models;

namespace Restaurant.Api.Tests;

public sealed class DailyReportingPostgresFactAttribute : FactAttribute
{
    public DailyReportingPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("REPORTING_TEST_DB")))
            Skip = "Set REPORTING_TEST_DB to a dedicated PostgreSQL database with all migrations applied.";
    }
}

public sealed class DailyReportingIntegrationTests
{
    private static readonly DateOnly Day = new(2026, 12, 4);
    // Asia/Tomsk is UTC+7; local midnight at the end of Day is 17:00 UTC.
    private static readonly DateTime Midnight = new(2026, 12, 4, 17, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task SeededDailyReportSeparatesLocalDatesAndCountsOrderHeaders()
    {
        var options = new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new RestaurantDbContext(options);
        await VerifySeededReportAsync(db);
    }

    [DailyReportingPostgresFact]
    public async Task PostgresDailyReportSeparatesLocalDatesAndCountsOrderHeaders()
    {
        var options = new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("REPORTING_TEST_DB")!).Options;
        await using var db = new RestaurantDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        await VerifySeededReportAsync(db);
        await transaction.RollbackAsync();
    }

    [Theory]
    [InlineData(2026, 3, 29, 23)]
    [InlineData(2026, 10, 25, 25)]
    public void LocalDayUsesBothMidnightOffsets(int year, int month, int day, int hours)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
        var (start, end) = DailyReportingQuery.GetUtcBounds(new DateOnly(year, month, day), zone);
        Assert.Equal(DateTimeKind.Utc, start.Kind);
        Assert.Equal(DateTimeKind.Utc, end.Kind);
        Assert.Equal(TimeSpan.FromHours(hours), end - start);
    }

    [Fact]
    public async Task MissingTimeZoneFailsInsteadOfSilentlyUsingServerTime()
    {
        var options = new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new RestaurantDbContext(options);
        var restaurant = new RestaurantAccount { Name = "No zone", Address = "Test address" };
        db.Restaurants.Add(restaurant);
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.ReadDailyReportAsync(restaurant.Id, Day));
    }

    private static async Task VerifySeededReportAsync(RestaurantDbContext db)
    {
        var first = new RestaurantAccount { Name = Guid.NewGuid().ToString(), Address = "Test address", TimeZoneId = "Asia/Tomsk" };
        var other = new RestaurantAccount { Name = Guid.NewGuid().ToString(), Address = "Test address", TimeZoneId = "Asia/Tomsk" };
        var user = new IdentityUser { Id = Guid.NewGuid().ToString() };
        var otherUser = new IdentityUser { Id = Guid.NewGuid().ToString() };
        db.Restaurants.AddRange(first, other);
        db.Users.AddRange(user, otherUser);
        await db.SaveChangesAsync();
        var member = new StaffMembership { RestaurantId = first.Id, UserId = user.Id };
        var otherMember = new StaffMembership { RestaurantId = other.Id, UserId = otherUser.Id };
        db.StaffMemberships.AddRange(member, otherMember);
        await db.SaveChangesAsync();
        var table = new DiningTable { RestaurantId = first.Id, TableNumber = 1, SeatCount = 4 };
        db.DiningTables.Add(table);
        await db.SaveChangesAsync();

        RestaurantOrder Order(StaffMembership actor, DateTime created, bool paid = false, DateTime? paidAt = null) => new()
        {
            RestaurantId = actor.RestaurantId, CreatedByStaffMembershipId = actor.Id,
            OrderType = RestaurantOrderTypes.Takeaway, CreatedAtUtc = created,
            Status = paid ? RestaurantOrderStates.Closed : RestaurantOrderStates.Sent,
            SentAtUtc = created, PaidAtUtc = paidAt
        };
        var sixDishOrder = Order(member, Midnight.AddMinutes(-20), true, Midnight.AddMinutes(-1));
        sixDishOrder.OrderType = RestaurantOrderTypes.DineIn;
        sixDishOrder.DiningTableId = table.Id;
        var partialOrder = Order(member, Midnight);
        var unpaidOrder = Order(member, Midnight.AddMinutes(2));
        var foreignOrder = Order(otherMember, Midnight.AddMinutes(-20), true, Midnight.AddMinutes(-1));
        db.Orders.AddRange(sixDishOrder, partialOrder, unpaidOrder, foreignOrder);
        await db.SaveChangesAsync();

        var batch = new KitchenSubmission { RestaurantId = first.Id, OrderId = sixDishOrder.Id,
            SequenceNumber = 1, SentAtUtc = sixDishOrder.CreatedAtUtc };
        db.KitchenSubmissions.Add(batch);
        var dishes = Enumerable.Range(1, 6).Select(i => new Dish { Name = $"Report test dish {i}",
            Price = i <= 2 ? 10m : 20m, Category = "Test" }).ToArray();
        db.Dishes.AddRange(dishes);
        await db.SaveChangesAsync();
        db.OrderItems.AddRange(dishes.Select((dish, index) => new RestaurantOrderItem
        {
            OrderId = sixDishOrder.Id, KitchenSubmissionId = batch.Id, DishId = dish.Id,
            SequenceNumber = index + 1, Quantity = 1, DishNameSnapshot = dish.Name,
            UnitPriceSnapshot = dish.Price, CreatedAtUtc = sixDishOrder.CreatedAtUtc,
            PreparationStatus = DishPreparationStates.Ready, PreparationStartedAtUtc = sixDishOrder.CreatedAtUtc,
            ReadyAtUtc = Midnight.AddMinutes(-5), ServiceStatus = DishServiceStates.Served,
            ServedAtUtc = Midnight.AddMinutes(-4)
        }));
        // A separate unpaid order has six units on one line; still one order.
        db.OrderItems.Add(new RestaurantOrderItem { OrderId = unpaidOrder.Id, DishId = dishes[0].Id,
            SequenceNumber = 1, Quantity = 6, DishNameSnapshot = dishes[0].Name,
            UnitPriceSnapshot = 10m, CreatedAtUtc = unpaidOrder.CreatedAtUtc });
        await db.SaveChangesAsync();

        Bill BillFor(RestaurantOrder order, decimal total, string currency) => new()
        {
            RestaurantId = order.RestaurantId, OrderId = order.Id, DiningTableId = order.DiningTableId,
            CurrencyCode = currency, SubtotalAmount = total, TotalAmount = total, CreatedAtUtc = order.CreatedAtUtc
        };
        var paidBill = BillFor(sixDishOrder, 100m, "RUB");
        var partialBill = BillFor(partialOrder, 80m, "USD");
        var unpaidBill = BillFor(unpaidOrder, 60m, "RUB");
        var foreignBill = BillFor(foreignOrder, 900m, "RUB");
        db.Bills.AddRange(paidBill, partialBill, unpaidBill, foreignBill);
        await db.SaveChangesAsync();

        PaymentRecord Entry(Bill bill, StaffMembership actor, decimal amount, DateTime timestamp,
            string kind = PaymentRecordKinds.Payment) => new()
        {
            RestaurantId = bill.RestaurantId, BillId = bill.Id, RecordedByStaffMembershipId = actor.Id,
            Amount = amount, RecordedAtUtc = timestamp, Kind = kind
        };
        var share1 = Entry(paidBill, member, 40m, Midnight.AddMinutes(-2));
        share1.ShareId = 1;
        var share2 = Entry(paidBill, member, 60m, Midnight.AddMinutes(-1));
        share2.ShareId = 2;
        db.PaymentRecords.AddRange(share1, share2,
            Entry(partialBill, member, 60m, Midnight.AddMinutes(1)),
            Entry(paidBill, member, 5m, Midnight, PaymentRecordKinds.Refund),
            Entry(foreignBill, otherMember, 900m, Midnight.AddMinutes(-1)));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        Assert.Equal(6, await db.OrderItems.CountAsync(i => i.OrderId == sixDishOrder.Id));
        var day1 = await db.ReadDailyReportAsync(first.Id, Day);
        Assert.Equal(Midnight, day1.EndUtc);
        Assert.Equal(Midnight.AddDays(-1), day1.StartUtc);
        Assert.Equal(1, day1.OrderCount);
        Assert.Equal(new DailyRevenue("RUB", 100m), Assert.Single(day1.RevenueByCurrency));

        var day2 = await db.ReadDailyReportAsync(first.Id, Day.AddDays(1));
        Assert.Equal(Midnight, day2.StartUtc);
        Assert.Equal(2, day2.OrderCount);
        Assert.Equal(new[] { new DailyRevenue("RUB", -5m), new DailyRevenue("USD", 60m) },
            day2.RevenueByCurrency.ToArray());

        var empty = await db.ReadDailyReportAsync(first.Id, Day.AddDays(2));
        Assert.Equal(0, empty.OrderCount);
        Assert.Empty(empty.RevenueByCurrency);
        var foreign = await db.ReadDailyReportAsync(other.Id, Day);
        Assert.Equal(1, foreign.OrderCount);
        Assert.Equal(new DailyRevenue("RUB", 900m), Assert.Single(foreign.RevenueByCurrency));
    }
}
