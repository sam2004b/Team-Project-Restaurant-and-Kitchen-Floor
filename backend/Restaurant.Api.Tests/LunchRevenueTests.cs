using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Data;
using Restaurant.Api.Models;
using Restaurant.Api.Services.Orders;

namespace Restaurant.Api.Tests;

public sealed class LunchRevenueTests
{
    private static readonly DateOnly Day = new(2026, 12, 4);
    // End of Dec 4 in Asia/Tomsk.
    private static readonly DateTime Midnight = new(2026, 12, 4, 17, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task InMemoryLunchRevenueReconcilesCompletedRevenue()
    {
        await using var db = new RestaurantDbContext(
            new DbContextOptionsBuilder<RestaurantDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        await VerifyAsync(db);
    }

    [DailyReportingPostgresFact]
    public async Task PostgresLunchRevenueReconcilesCompletedRevenue()
    {
        await using var db = new RestaurantDbContext(
            new DbContextOptionsBuilder<RestaurantDbContext>()
                .UseNpgsql(Environment.GetEnvironmentVariable("REPORTING_TEST_DB")!).Options);
        await using var tx = await db.Database.BeginTransactionAsync();
        await VerifyAsync(db);
        await tx.RollbackAsync();
    }

    [Fact]
    public void EqualRegularAndLunchPricesStillRecordTheActualPricingMode()
    {
        var dish = new Dish
        {
            Price = 10m, LunchPrice = 10m, LunchDays = new[] { 1 },
            LunchStartTime = new TimeOnly(12, 0), LunchEndTime = new TimeOnly(14, 0)
        };
        var monday = new DateTimeOffset(2024, 12, 2, 5, 0, 0, TimeSpan.Zero);
        Assert.True(LunchPriceSelector.TrySelect(dish, "Asia/Tomsk", monday,
            out var price, out var isLunch));
        Assert.Equal(10m, price);
        Assert.True(isLunch);
        Assert.True(LunchPriceSelector.TrySelect(dish, "Asia/Tomsk", monday.AddHours(2),
            out price, out isLunch));
        Assert.Equal(10m, price);
        Assert.False(isLunch);
    }

    [Fact]
    public async Task DaylightSavingDateRangeUsesLocalMidnight()
    {
        await using var db = new RestaurantDbContext(
            new DbContextOptionsBuilder<RestaurantDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
        var day = new DateOnly(2024, 3, 31);
        var (start, end) = DailyReportingQuery.GetUtcBounds(day, zone);
        Assert.Equal(TimeSpan.FromHours(23), end - start);
        var member = await SeedRestaurantAsync(db, zone.Id);
        var dish = await SeedDishAsync(db);
        await AddBillAsync(db, member, dish, start.AddTicks(-10), "EUR", new[] { (10m, (bool?)true) });
        await AddBillAsync(db, member, dish, start, "EUR", new[] { (20m, (bool?)true) });
        await AddBillAsync(db, member, dish, end, "EUR", new[] { (30m, (bool?)false) });
        db.ChangeTracker.Clear();
        var report = await db.ReadLunchRevenueAsync(member.RestaurantId, day, day, zone);
        Assert.Equal(new LunchRevenueByCurrency("EUR", 20m, 0m, 0m, 20m, 20m, 0m, 0m),
            Assert.Single(report.RevenueByCurrency));
    }

    private static async Task VerifyAsync(RestaurantDbContext db)
    {
        var member = await SeedRestaurantAsync(db, "Asia/Tomsk");
        var foreign = await SeedRestaurantAsync(db, "Asia/Tomsk");
        var dish = await SeedDishAsync(db);

        // A mixed bill has two lunch lines and one regular line, two payments,
        // and a partial refund on the following local day.
        var mixed = await AddBillAsync(db, member, dish, Midnight.AddMinutes(-1), "RUB",
            new[] { (20m, (bool?)true), (40m, (bool?)true), (40m, (bool?)false) },
            split: true);
        db.PaymentRecords.Add(Entry(mixed, member, 25m, Midnight, PaymentRecordKinds.Refund));

        // A different currency must never be merged into RUB.
        await AddBillAsync(db, member, dish, Midnight.AddMinutes(-2), "USD",
            new[] { (15m, (bool?)false) });
        // Legacy price snapshots have no reliable historical lunch indicator.
        await AddBillAsync(db, member, dish, Midnight.AddDays(-1), "RUB",
            new[] { (10m, (bool?)null) });
        // End-exclusive boundary: payment and gross sale belong to the next day.
        await AddBillAsync(db, member, dish, Midnight, "USD", new[] { (12m, (bool?)false) });

        await AddBillAsync(db, member, dish, Midnight.AddMinutes(-3), "RUB",
            new[] { (100m, (bool?)true) }, status: RestaurantOrderStates.Cancelled);
        await AddBillAsync(db, member, dish, Midnight.AddMinutes(-3), "RUB",
            new[] { (100m, (bool?)true) }, status: RestaurantOrderStates.Sent);
        await AddBillAsync(db, foreign, dish, Midnight.AddMinutes(-3), "RUB",
            new[] { (900m, (bool?)true) });
        // Later menu/rule edits must not change historical classification or value.
        dish.Price = 999m;
        dish.LunchPrice = null;
        dish.LunchDays = null;
        dish.LunchStartTime = null;
        dish.LunchEndTime = null;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tomsk");
        var restaurantId = member.RestaurantId;
        var first = await db.ReadLunchRevenueAsync(restaurantId, Day, Day, zone);
        Assert.Equal(new[]
        {
            new LunchRevenueByCurrency("RUB", 60m, 40m, 10m, 110m, 60m, 40m, 10m),
            new LunchRevenueByCurrency("USD", 0m, 15m, 0m, 15m, 0m, 15m, 0m)
        }, first.RevenueByCurrency.ToArray());

        var next = await db.ReadLunchRevenueAsync(restaurantId, Day.AddDays(1), Day.AddDays(1), zone);
        Assert.Equal(new[]
        {
            new LunchRevenueByCurrency("RUB", -15m, -10m, 0m, -25m, 0m, 0m, 0m),
            new LunchRevenueByCurrency("USD", 0m, 12m, 0m, 12m, 0m, 12m, 0m)
        }, next.RevenueByCurrency.ToArray());

        var both = await db.ReadLunchRevenueAsync(restaurantId, Day, Day.AddDays(1), zone);
        var existing = await db.ReadSalesReportAsync(restaurantId, Day, Day.AddDays(1));
        Assert.Equal(existing.CompletedRevenueByCurrency.ToArray(),
            both.RevenueByCurrency.Select(r => new DailyRevenue(r.CurrencyCode, r.TotalRevenue)).ToArray());
        Assert.Equal(85m, both.RevenueByCurrency.Single(r => r.CurrencyCode == "RUB").TotalRevenue);
        Assert.Equal(137m, both.RevenueByCurrency.Sum(r =>
            r.LunchGrossSales + r.NonLunchGrossSales + r.UnclassifiedGrossSales));
        var empty = await db.ReadLunchRevenueAsync(restaurantId, Day.AddDays(2), Day.AddDays(2), zone);
        Assert.Empty(empty.RevenueByCurrency);
        var other = await db.ReadLunchRevenueAsync(foreign.RestaurantId, Day, Day, zone);
        Assert.Equal(900m, Assert.Single(other.RevenueByCurrency).LunchRevenue);
    }

    private static async Task<StaffMembership> SeedRestaurantAsync(RestaurantDbContext db, string zone)
    {
        var restaurant = new RestaurantAccount
        {
            Name = Guid.NewGuid().ToString(), Address = "Test address", TimeZoneId = zone
        };
        var user = new IdentityUser { Id = Guid.NewGuid().ToString() };
        db.Restaurants.Add(restaurant);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var member = new StaffMembership { RestaurantId = restaurant.Id, UserId = user.Id };
        db.StaffMemberships.Add(member);
        await db.SaveChangesAsync();
        return member;
    }

    private static async Task<Dish> SeedDishAsync(RestaurantDbContext db)
    {
        var dish = new Dish
        {
            Name = "Lunch revenue " + Guid.NewGuid(), Category = "Test", Price = 40m,
            LunchPrice = 20m, LunchDays = new[] { 5 },
            LunchStartTime = new TimeOnly(12, 0), LunchEndTime = new TimeOnly(14, 0)
        };
        db.Dishes.Add(dish);
        await db.SaveChangesAsync();
        return dish;
    }

    private static async Task<Bill> AddBillAsync(RestaurantDbContext db, StaffMembership member,
        Dish dish, DateTime paidAt, string currency, (decimal Price, bool? Lunch)[] lines,
        bool split = false, string status = RestaurantOrderStates.Closed)
    {
        var created = paidAt.AddHours(-2);
        var order = new RestaurantOrder
        {
            RestaurantId = member.RestaurantId, CreatedByStaffMembershipId = member.Id,
            OrderType = RestaurantOrderTypes.Takeaway, Status = status,
            CreatedAtUtc = created, SentAtUtc = created,
            PaidAtUtc = status == RestaurantOrderStates.Closed ? paidAt : null
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        var batch = new KitchenSubmission
        {
            RestaurantId = member.RestaurantId, OrderId = order.Id,
            SequenceNumber = 1, SentAtUtc = created
        };
        db.KitchenSubmissions.Add(batch);
        await db.SaveChangesAsync();
        db.OrderItems.AddRange(lines.Select((line, i) => new RestaurantOrderItem
        {
            OrderId = order.Id, KitchenSubmissionId = batch.Id, DishId = dish.Id,
            SequenceNumber = i + 1, Quantity = 1, DishNameSnapshot = dish.Name,
            UnitPriceSnapshot = line.Price, IsLunchPriceSnapshot = line.Lunch,
            CreatedAtUtc = created, PreparationStatus = DishPreparationStates.Ready,
            PreparationStartedAtUtc = created, ReadyAtUtc = created.AddMinutes(1),
            ServiceStatus = DishServiceStates.Served, ServedAtUtc = created.AddMinutes(2)
        }));
        var subtotal = lines.Sum(l => l.Price);
        var bill = new Bill
        {
            RestaurantId = member.RestaurantId, OrderId = order.Id, CurrencyCode = currency,
            SubtotalAmount = subtotal, TotalAmount = subtotal, CreatedAtUtc = created
        };
        db.Bills.Add(bill);
        await db.SaveChangesAsync();
        if (split)
        {
            db.PaymentRecords.Add(Entry(bill, member, subtotal / 2m, paidAt.AddSeconds(-1)));
            db.PaymentRecords.Add(Entry(bill, member, subtotal / 2m, paidAt));
        }
        else
        {
            db.PaymentRecords.Add(Entry(bill, member,
                status == RestaurantOrderStates.Sent ? subtotal / 2m : subtotal, paidAt));
        }
        await db.SaveChangesAsync();
        return bill;
    }

    private static PaymentRecord Entry(Bill bill, StaffMembership member,
        decimal amount, DateTime at, string kind = PaymentRecordKinds.Payment) => new()
    {
        BillId = bill.Id, RestaurantId = bill.RestaurantId,
        RecordedByStaffMembershipId = member.Id, Amount = amount,
        RecordedAtUtc = at, Kind = kind
    };
}
