using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Controllers;
using Restaurant.Api.Data;
using Restaurant.Api.Models;
using Restaurant.Api.Security;

namespace Restaurant.Api.Tests;

public sealed class DailyReportsControllerTests
{
    [Fact]
    public async Task OrderCountReturnsDistinctOrderHeaderCountForRestaurantLocalDate()
    {
        await using var db = CreateDb();
        var restaurant = new RestaurantAccount
        {
            Name = "Reporting restaurant",
            Address = "Test address",
            TimeZoneId = "Asia/Tomsk"
        };
        db.Restaurants.Add(restaurant);
        var user = new IdentityUser { Id = Guid.NewGuid().ToString(), UserName = Guid.NewGuid().ToString() };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var membership = new StaffMembership { RestaurantId = restaurant.Id, UserId = user.Id };
        db.StaffMemberships.Add(membership);
        await db.SaveChangesAsync();
        db.Orders.AddRange(
            new RestaurantOrder
            {
                RestaurantId = restaurant.Id,
                CreatedByStaffMembershipId = membership.Id,
                CreatedAtUtc = new DateTime(2026, 12, 4, 17, 1, 0, DateTimeKind.Utc)
            },
            new RestaurantOrder
            {
                RestaurantId = restaurant.Id,
                CreatedByStaffMembershipId = membership.Id,
                CreatedAtUtc = new DateTime(2026, 12, 4, 16, 59, 0, DateTimeKind.Utc)
            });
        await db.SaveChangesAsync();

        var controller = CreateController(db, restaurant.Id);
        var result = await controller.OrderCount(new DateOnly(2026, 12, 5));

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<DailyOrderCountResponse>(ok.Value);
        Assert.Equal(1, response.OrderCount);
        Assert.Equal(new DateOnly(2026, 12, 5), response.Date);
    }

    [Fact]
    public async Task DailyRevenueReturnsEmptyCurrencyListWhenNoPaymentsExist()
    {
        await using var db = CreateDb();
        var restaurant = new RestaurantAccount
        {
            Name = "Reporting restaurant",
            Address = "Test address",
            TimeZoneId = "Asia/Tomsk"
        };
        db.Restaurants.Add(restaurant);
        await db.SaveChangesAsync();

        var controller = CreateController(db, restaurant.Id);
        var result = await controller.DailyRevenue(new DateOnly(2026, 12, 5));

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<DailyRevenueResponse>(ok.Value);
        Assert.Empty(response.RevenueByCurrency);
    }

    [Fact]
    public async Task ReportsRequireConfiguredRestaurantTimeZone()
    {
        await using var db = CreateDb();
        var restaurant = new RestaurantAccount { Name = "No zone", Address = "Test address" };
        db.Restaurants.Add(restaurant);
        await db.SaveChangesAsync();

        var controller = CreateController(db, restaurant.Id);
        var result = await controller.OrderCount(new DateOnly(2026, 12, 5));

        Assert.IsType<ConflictObjectResult>(result);
    }

    private static RestaurantDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        return new RestaurantDbContext(options);
    }

    private static DailyReportsController CreateController(RestaurantDbContext db, int restaurantId)
    {
        var controller = new DailyReportsController(db);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                {
                    new Claim(StaffSessionClaims.RestaurantId, restaurantId.ToString()),
                    new Claim(ClaimTypes.Role, StaffRoleNames.Administrator)
                }, "Test"))
            }
        };
        return controller;
    }
}
