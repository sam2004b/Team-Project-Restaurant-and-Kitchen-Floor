using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Restaurant.Api.Data;
using Restaurant.Api.Models;
using Xunit;

namespace Restaurant.Api.Tests;

public sealed class TakeawayDataModelTests
{
    [Fact]
    public void SchemaSupportsTablelessOrdersAndDependentRecords()
    {
        var options = new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        using var db = new RestaurantDbContext(options);
        var model = db.GetService<IDesignTimeModel>().Model;
        var order = model.FindEntityType(typeof(RestaurantOrder))!;
        Assert.True(order.FindProperty(nameof(RestaurantOrder.DiningTableId))!.IsNullable);
        Assert.Equal(RestaurantOrderTypes.DineIn, order.FindProperty(nameof(RestaurantOrder.OrderType))!.GetDefaultValue());
        Assert.Contains(order.GetCheckConstraints(), c => c.Name == "CK_orders_type_table");
        Assert.Contains(order.GetForeignKeys(), fk => fk.PrincipalEntityType.ClrType == typeof(DiningTable) && !fk.IsRequired);
        foreach (var type in new[] { typeof(Bill), typeof(OrderChangeAudit), typeof(OrderHistoryEvent), typeof(WaiterNotification) })
        {
            var entity = model.FindEntityType(type)!;
            Assert.True(entity.FindProperty("DiningTableId")!.IsNullable);
            Assert.Contains(entity.GetForeignKeys(), fk => fk.PrincipalEntityType.ClrType == typeof(RestaurantOrder) &&
                fk.Properties.Select(p => p.Name).SequenceEqual(new[] { "RestaurantId", "OrderId" }));
        }
    }

    [Fact]
    public async Task TakeawayHeaderCanBePersistedWithoutTable()
    {
        var options = new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new RestaurantDbContext(options);
        var order = new RestaurantOrder { RestaurantId = 1, CreatedByStaffMembershipId = 1,
            OrderType = RestaurantOrderTypes.Takeaway };
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var saved = await db.Orders.SingleAsync();
        Assert.Equal(RestaurantOrderTypes.Takeaway, saved.OrderType);
        Assert.Null(saved.DiningTableId);
        Assert.Null(saved.SeatNumber);
        Assert.Equal(RestaurantOrderTypes.DineIn, new RestaurantOrder().OrderType);
    }
}
