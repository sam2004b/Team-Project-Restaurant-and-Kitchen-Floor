using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Data;
using Restaurant.Api.Models;

namespace Restaurant.Api.Tests;

public sealed class SalesReportingIntegrationTests
{
    private static readonly DateOnly Day = new(2026, 12, 4);
    private static readonly DateTime Midnight = new(2026, 12, 4, 17, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task InMemorySalesReportUsesPaidOrdersAndPreservesTies()
    {
        var options = new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new RestaurantDbContext(options);
        await VerifySalesAsync(db);
    }

    [DailyReportingPostgresFact]
    public async Task PostgresSalesReportUsesPaidOrdersAndPreservesTies()
    {
        var options = new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("REPORTING_TEST_DB")!).Options;
        await using var db = new RestaurantDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        await VerifySalesAsync(db);
        await transaction.RollbackAsync();
    }

    private static async Task VerifySalesAsync(RestaurantDbContext db)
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
        var cancelledOrder = Order(member, Midnight.AddMinutes(-10));
        cancelledOrder.Status = RestaurantOrderStates.Cancelled;
        var laterPaidOrder = Order(member, Midnight.AddMinutes(-10), true, Midnight.AddMinutes(1));
        var foreignOrder = Order(otherMember, Midnight.AddMinutes(-20), true, Midnight.AddMinutes(-1));
        db.Orders.AddRange(sixDishOrder, partialOrder, unpaidOrder, cancelledOrder, laterPaidOrder, foreignOrder);
        await db.SaveChangesAsync();

        var batch = new KitchenSubmission { RestaurantId = first.Id, OrderId = sixDishOrder.Id,
            SequenceNumber = 1, SentAtUtc = sixDishOrder.CreatedAtUtc };
        var laterBatch = new KitchenSubmission { RestaurantId = first.Id, OrderId = laterPaidOrder.Id,
            SequenceNumber = 1, SentAtUtc = laterPaidOrder.CreatedAtUtc };
        var foreignBatch = new KitchenSubmission { RestaurantId = other.Id, OrderId = foreignOrder.Id,
            SequenceNumber = 1, SentAtUtc = foreignOrder.CreatedAtUtc };
        db.KitchenSubmissions.AddRange(batch, laterBatch, foreignBatch);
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
        RestaurantOrderItem ServedLine(RestaurantOrder order, KitchenSubmission submission, int quantity, string name, decimal price) => new()
        {
            OrderId = order.Id, KitchenSubmissionId = submission.Id, DishId = dishes[0].Id,
            SequenceNumber = 1, Quantity = quantity, DishNameSnapshot = name, UnitPriceSnapshot = price,
            CreatedAtUtc = order.CreatedAtUtc, PreparationStatus = DishPreparationStates.Ready,
            PreparationStartedAtUtc = order.CreatedAtUtc, ReadyAtUtc = order.CreatedAtUtc.AddMinutes(1),
            ServiceStatus = DishServiceStates.Served, ServedAtUtc = order.CreatedAtUtc.AddMinutes(2)
        };
        db.OrderItems.AddRange(ServedLine(laterPaidOrder, laterBatch, 2, "Renamed dish", 15m),
            ServedLine(foreignOrder, foreignBatch, 9, dishes[0].Name, 100m));
        // Defensive fixture: a cancelled header with a retained draft line.
        db.OrderItems.Add(new RestaurantOrderItem { OrderId = cancelledOrder.Id, DishId = dishes[0].Id,
            SequenceNumber = 1, Quantity = 99, DishNameSnapshot = dishes[0].Name,
            UnitPriceSnapshot = 10m, CreatedAtUtc = cancelledOrder.CreatedAtUtc });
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
        var laterBill = BillFor(laterPaidOrder, 30m, "RUB");
        db.Bills.AddRange(paidBill, partialBill, unpaidBill, foreignBill, laterBill);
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
            Entry(foreignBill, otherMember, 900m, Midnight.AddMinutes(-1)),
            Entry(laterBill, member, 10m, Midnight.AddMinutes(-1)),
            Entry(laterBill, member, 20m, Midnight.AddMinutes(1)));
        await db.SaveChangesAsync();

        // Menu prices may change later; historical sales remain based on the
        // unit prices captured on each order item.
        foreach (var dish in dishes)
            dish.Price = 999m;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var report = await db.ReadSalesReportAsync(first.Id, Day, Day);
        var daily = await db.ReadDailyReportAsync(first.Id, Day);
        Assert.Equal(daily.RevenueByCurrency.ToArray(), report.RevenueByCurrency.ToArray());
        Assert.Equal(new DailyRevenue("RUB", 110m), Assert.Single(report.RevenueByCurrency));
        Assert.Equal(new DailyRevenue("RUB", 100m), Assert.Single(report.CompletedRevenueByCurrency));
        Assert.Equal(6, report.Dishes.Count);
        Assert.All(report.Dishes, d => Assert.Equal(1L, d.UnitsSold));
        Assert.Equal(100m, report.Dishes.Sum(d => d.GrossSales));
        Assert.Equal(report.Dishes.Select(d => d.DishId).OrderBy(id => id).ToArray(),
            report.Dishes.Select(d => d.DishId).ToArray());

        var next = await db.ReadSalesReportAsync(first.Id, Day.AddDays(1), Day.AddDays(1));
        Assert.Equal(new[] { new DailyRevenue("RUB", 15m), new DailyRevenue("USD", 60m) }, next.RevenueByCurrency.ToArray());
        Assert.Equal(new DailyRevenue("RUB", 15m), Assert.Single(next.CompletedRevenueByCurrency));
        var sold = Assert.Single(next.Dishes);
        Assert.Equal(dishes[0].Id, sold.DishId);
        Assert.Equal(2L, sold.UnitsSold);
        Assert.Equal(30m, sold.GrossSales);

        var both = await db.ReadSalesReportAsync(first.Id, Day, Day.AddDays(1));
        Assert.Equal(new[] { new DailyRevenue("RUB", 125m), new DailyRevenue("USD", 60m) }, both.RevenueByCurrency.ToArray());
        Assert.Equal(new DailyRevenue("RUB", 125m), Assert.Single(both.CompletedRevenueByCurrency));
        Assert.Equal(6, both.Dishes.Count); // Renaming does not split a dish ID.
        Assert.Equal(dishes[0].Id, both.Dishes[0].DishId);
        Assert.Equal(3L, both.Dishes[0].UnitsSold);
        Assert.Equal(40m, both.Dishes[0].GrossSales);
        Assert.Equal(130m, both.Dishes.Sum(d => d.GrossSales));
        var foreign = await db.ReadSalesReportAsync(other.Id, Day, Day);
        Assert.Equal(9L, Assert.Single(foreign.Dishes).UnitsSold);
        var empty = await db.ReadSalesReportAsync(first.Id, Day.AddDays(2), Day.AddDays(2));
        Assert.Empty(empty.Dishes);
        Assert.Empty(empty.RevenueByCurrency);
        Assert.Empty(empty.CompletedRevenueByCurrency);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => db.ReadSalesReportAsync(first.Id, Day.AddDays(1), Day));
    }
}
