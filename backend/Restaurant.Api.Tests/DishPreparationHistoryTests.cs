using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Data;
using Restaurant.Api.Models;
using Restaurant.Api.Services.Orders;
using Xunit;

namespace Restaurant.Api.Tests;

public sealed class DishPreparationHistoryTests
{
    [Fact]
    public async Task OrderHistory_ReturnsIndependentPreparationTimes()
    {
        var options = new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase($"preparation-history-{Guid.NewGuid():N}").Options;
        await using var db = new RestaurantDbContext(options);
        var start = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);

        db.Users.Add(new IdentityUser { Id = "waiter-a", UserName = "Alice" });
        db.StaffMemberships.Add(new StaffMembership
        {
            Id = 11, RestaurantId = 1, UserId = "waiter-a", Role = StaffRoleNames.Waiter
        });
        db.DiningTables.Add(new DiningTable
        {
            Id = 201, RestaurantId = 1, TableNumber = 7, SeatCount = 4
        });
        db.Orders.Add(new RestaurantOrder
        {
            Id = 51, RestaurantId = 1, DiningTableId = 201,
            CreatedByStaffMembershipId = 11, Status = RestaurantOrderStates.Sent,
            SentAtUtc = start
        });
        db.KitchenSubmissions.Add(new KitchenSubmission
        {
            Id = 101, RestaurantId = 1, OrderId = 51, SequenceNumber = 1, SentAtUtc = start
        });

        RestaurantOrderItem Item(int id, string status, DateTime? started, DateTime? ready) =>
            new()
            {
                Id = id, OrderId = 51, KitchenSubmissionId = 101, DishId = id,
                DishNameSnapshot = $"Dish {id}", Quantity = 1, SequenceNumber = id - 300,
                PreparationStatus = status, PreparationStartedAtUtc = started, ReadyAtUtc = ready
            };

        db.OrderItems.AddRange(
            Item(301, DishPreparationStates.Ready, start, start.AddMinutes(8)),
            Item(302, DishPreparationStates.Ready, start.AddMinutes(2), start.AddMinutes(14)),
            Item(303, DishPreparationStates.Preparing, start, null),
            Item(304, DishPreparationStates.Ready, start.AddMinutes(8), start));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var service = new OrderHistoryQueryService(db);
        var response = await service.GetDetailsAsync(1, 11, true, 51);
        Assert.NotNull(response);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(response,
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        var items = json.RootElement.GetProperty("items");
        Assert.Equal(4, items.GetArrayLength());
        Assert.Equal(480d, items[0].GetProperty("preparationDurationSeconds").GetDouble());
        Assert.Equal(720d, items[1].GetProperty("preparationDurationSeconds").GetDouble());
        Assert.Equal("Completed", items[0].GetProperty("preparationMeasurementStatus").GetString());
        Assert.Equal(JsonValueKind.Null, items[2].GetProperty("preparationDurationSeconds").ValueKind);
        Assert.Equal("InProgress", items[2].GetProperty("preparationMeasurementStatus").GetString());
        Assert.True(items[3].GetProperty("hasInconsistentTimestamps").GetBoolean());
        Assert.Equal("Invalid", items[3].GetProperty("preparationMeasurementStatus").GetString());
        Assert.Equal(JsonValueKind.Null, items[3].GetProperty("preparationDurationSeconds").ValueKind);
        Assert.Null(await service.GetDetailsAsync(2, 11, true, 51));
    }
}
