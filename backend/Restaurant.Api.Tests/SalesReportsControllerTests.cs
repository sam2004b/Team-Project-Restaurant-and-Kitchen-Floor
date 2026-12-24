using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Controllers;
using Restaurant.Api.Data;
using Restaurant.Api.Models;
using Restaurant.Api.Security;

namespace Restaurant.Api.Tests;

public sealed class SalesReportsControllerTests
{
    [Fact]
    public async Task BestSellingDishesReturnsEmptyListForPeriodWithoutCompletedSales()
    {
        await using var db = CreateDb();
        var restaurant = new RestaurantAccount
        {
            Name = "Sales report restaurant",
            Address = "Test address",
            TimeZoneId = "Asia/Tomsk"
        };
        db.Restaurants.Add(restaurant);
        await db.SaveChangesAsync();

        var controller = CreateController(db, restaurant.Id);
        var result = await controller.BestSellingDishes(
            new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 7));

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<BestSellingDishesResponse>(ok.Value);
        Assert.Empty(response.Dishes);
        Assert.Equal(new DateOnly(2026, 12, 1), response.FromDate);
        Assert.Equal(new DateOnly(2026, 12, 7), response.ThroughDate);
    }

    [Fact]
    public async Task PerformanceReturnsZeroOrderCountAndEmptyRevenueForEmptyPeriod()
    {
        await using var db = CreateDb();
        var restaurant = new RestaurantAccount
        {
            Name = "Sales report restaurant",
            Address = "Test address",
            TimeZoneId = "Asia/Tomsk"
        };
        db.Restaurants.Add(restaurant);
        await db.SaveChangesAsync();

        var controller = CreateController(db, restaurant.Id);
        var result = await controller.Performance(
            new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 7));

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<SalesPerformanceResponse>(ok.Value);
        Assert.Equal(0, response.OrderCount);
        Assert.Empty(response.RevenueByCurrency);
        Assert.Empty(response.CompletedRevenueByCurrency);
        Assert.Empty(response.BestSellingDishes);
    }

    [Fact]
    public async Task ReportEndpointsRequireBothPeriodDates()
    {
        await using var db = CreateDb();
        var controller = CreateController(db, 1);

        var result = await controller.Performance(new DateOnly(2026, 12, 1), null);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task ReportEndpointsRejectReversedDateRange()
    {
        await using var db = CreateDb();
        var controller = CreateController(db, 1);

        var result = await controller.BestSellingDishes(
            new DateOnly(2026, 12, 8), new DateOnly(2026, 12, 1));

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task ReportsRequireAdministratorRole()
    {
        var authorization = typeof(SalesReportsController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Cast<AuthorizeAttribute>()
            .Single();

        Assert.Equal(StaffRoleNames.Administrator, authorization.Roles);
    }

    [Fact]
    public async Task ReportsRequireConfiguredRestaurantTimeZone()
    {
        await using var db = CreateDb();
        var restaurant = new RestaurantAccount
        {
            Name = "No timezone",
            Address = "Test address"
        };
        db.Restaurants.Add(restaurant);
        await db.SaveChangesAsync();

        var controller = CreateController(db, restaurant.Id);
        var result = await controller.Performance(
            new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 7));

        Assert.IsType<ConflictObjectResult>(result);
    }

    [Fact]
    public async Task LunchReportValidatesDateRangeAndReturnsEmptyReport()
    {
        await using var db = CreateDb();
        var restaurant = new RestaurantAccount
        {
            Name = "Lunch report restaurant", Address = "Test address", TimeZoneId = "Asia/Tomsk"
        };
        db.Restaurants.Add(restaurant);
        await db.SaveChangesAsync();
        var controller = CreateController(db, restaurant.Id);
        var day = new DateOnly(2026, 12, 4);

        Assert.IsType<BadRequestObjectResult>(await controller.LunchRevenue(day, null));
        Assert.IsType<BadRequestObjectResult>(await controller.LunchRevenue(day, day.AddDays(-1)));
        var ok = Assert.IsType<OkObjectResult>(await controller.LunchRevenue(day, day));
        var response = Assert.IsType<LunchRevenueReport>(ok.Value);
        Assert.Empty(response.RevenueByCurrency);
        Assert.Equal("Asia/Tomsk", response.TimeZoneId);

        restaurant.TimeZoneId = "Invalid/Zone";
        await db.SaveChangesAsync();
        Assert.IsType<ConflictObjectResult>(await controller.LunchRevenue(day, day));
        var unauthorized = CreateController(db, 0);
        Assert.IsType<UnauthorizedResult>(await unauthorized.LunchRevenue(day, day));
    }

    private static RestaurantDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        return new RestaurantDbContext(options);
    }

    private static SalesReportsController CreateController(RestaurantDbContext db, int restaurantId)
    {
        var controller = new SalesReportsController(db);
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
