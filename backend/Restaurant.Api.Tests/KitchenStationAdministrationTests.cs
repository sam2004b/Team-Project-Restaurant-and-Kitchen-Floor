using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Restaurant.Api.Controllers;
using Restaurant.Api.Data;
using Restaurant.Api.Dtos.Settings;
using Restaurant.Api.Models;
using Restaurant.Api.Security;
using Restaurant.Api.Services.Administration;

namespace Restaurant.Api.Tests;

public sealed class StationPostgresFactAttribute : FactAttribute
{
    public StationPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("STATION_TEST_DB")))
            Skip = "Set STATION_TEST_DB to a dedicated PostgreSQL database with all migrations applied.";
    }
}

public sealed class KitchenStationAdministrationTests
{
    [Fact]
    public void ControllerRequiresAdministratorAndDoesNotExposeDelete()
    {
        var controller = typeof(KitchenStationsController);
        var authorization = Assert.Single(controller.GetCustomAttributes(typeof(AuthorizeAttribute), true));
        Assert.Equal(StaffRoleNames.Administrator, ((AuthorizeAttribute)authorization).Roles);
        Assert.DoesNotContain(controller.GetMethods(),
            method => method.IsDefined(typeof(HttpDeleteAttribute), true));
    }

    [StationPostgresFact]
    public async Task StationActionsEnforceNamesScopeAndSoftDeactivation()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<RestaurantDbContext>(o =>
            o.UseNpgsql(Environment.GetEnvironmentVariable("STATION_TEST_DB")!));
        services.AddIdentityCore<IdentityUser>().AddEntityFrameworkStores<RestaurantDbContext>();
        services.AddScoped<RestaurantAccessService>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RestaurantDbContext>();
        var access = scope.ServiceProvider.GetRequiredService<RestaurantAccessService>();
        var admin = new IdentityUser { Id = Guid.NewGuid().ToString() };
        var waiter = new IdentityUser { Id = Guid.NewGuid().ToString() };
        var a = new RestaurantAccount { Name = Guid.NewGuid().ToString(), Address = "Station test A" };
        var b = new RestaurantAccount { Name = Guid.NewGuid().ToString(), Address = "Station test B" };

        try
        {
            db.Users.AddRange(admin, waiter);
            db.Restaurants.AddRange(a, b);
            await db.SaveChangesAsync();
            db.StaffMemberships.AddRange(
                new StaffMembership { RestaurantId = a.Id, UserId = admin.Id, Role = StaffRoleNames.Administrator },
                new StaffMembership { RestaurantId = b.Id, UserId = admin.Id, Role = StaffRoleNames.Administrator },
                new StaffMembership { RestaurantId = a.Id, UserId = waiter.Id, Role = StaffRoleNames.Waiter });
            await db.SaveChangesAsync();

            // Simulate each request's fresh tracking state. HTTP middleware and JWT
            // integration are exercised separately in the QA task.
            KitchenStationsController Controller(int restaurantId, string userId, string role)
            {
                db.ChangeTracker.Clear();
                return new KitchenStationsController(db, access)
                {
                    ControllerContext = new ControllerContext
                    {
                        HttpContext = new DefaultHttpContext
                        {
                            User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                            {
                                new Claim(ClaimTypes.NameIdentifier, userId),
                                new Claim(ClaimTypes.Role, role),
                                new Claim(StaffSessionClaims.RestaurantId, restaurantId.ToString())
                            }, "Test"))
                        }
                    }
                };
            }

            KitchenStationsController A() => Controller(a.Id, admin.Id, StaffRoleNames.Administrator);
            KitchenStationsController B() => Controller(b.Id, admin.Id, StaffRoleNames.Administrator);
            var ct = CancellationToken.None;

            var created = Assert.IsType<CreatedAtActionResult>(
                await A().Create(a.Id, new(" Hot "), ct));
            var hot = Assert.IsType<KitchenStationView>(created.Value);
            Assert.Equal("Hot", hot.Name);
            Assert.True(hot.IsActive);
            Assert.IsType<ConflictObjectResult>(await A().Create(a.Id, new("hot"), ct));

            var cold = Assert.IsType<KitchenStationView>(Assert.IsType<CreatedAtActionResult>(
                await A().Create(a.Id, new("Cold"), ct)).Value);
            var foreign = Assert.IsType<KitchenStationView>(Assert.IsType<CreatedAtActionResult>(
                await B().Create(b.Id, new("HOT"), ct)).Value);

            Assert.IsType<BadRequestObjectResult>(await A().Create(a.Id, new("  "), ct));
            Assert.IsType<BadRequestObjectResult>(await A().Create(a.Id, new(new string('x', 101)), ct));
            Assert.IsType<ConflictObjectResult>(await A().Rename(a.Id, cold.Id, new("HOT"), ct));
            var renamed = Assert.IsType<KitchenStationView>(Assert.IsType<OkObjectResult>(
                await A().Rename(a.Id, cold.Id, new("Grill"), ct)).Value);
            Assert.Equal(cold.Id, renamed.Id);
            Assert.Equal("Grill", renamed.Name);

            Assert.IsType<NotFoundResult>(await A().Get(a.Id, foreign.Id, ct));
            Assert.IsType<NotFoundResult>(await A().Rename(a.Id, foreign.Id, new("Other"), ct));
            Assert.IsType<NotFoundResult>(await A().Deactivate(a.Id, foreign.Id, ct));
            Assert.IsType<ForbidResult>(await A().List(b.Id, ct));
            Assert.IsType<ForbidResult>(await Controller(a.Id, waiter.Id, StaffRoleNames.Waiter).List(a.Id, ct));

            for (var i = 0; i < 2; i++)
            {
                var inactive = Assert.IsType<KitchenStationView>(Assert.IsType<OkObjectResult>(
                    await A().Deactivate(a.Id, cold.Id, ct)).Value);
                Assert.False(inactive.IsActive);
            }
            Assert.IsType<ConflictObjectResult>(await A().Create(a.Id, new("grill"), ct));
            var listed = Assert.IsAssignableFrom<IEnumerable<KitchenStationView>>(
                Assert.IsType<OkObjectResult>(await A().List(a.Id, ct)).Value);
            Assert.Equal(2, listed.Count());
            Assert.All(listed, s => Assert.Equal(a.Id, s.RestaurantId));
            Assert.Contains(listed, s => s.Id == cold.Id && !s.IsActive);
        }
        finally
        {
            // Dedicated test DB only. Remove just this fixture's rows.
            db.ChangeTracker.Clear();
            if (a.Id > 0 && b.Id > 0)
            {
                await db.KitchenStations.Where(s => s.RestaurantId == a.Id || s.RestaurantId == b.Id).ExecuteDeleteAsync();
                await db.StaffMemberships.Where(m => m.RestaurantId == a.Id || m.RestaurantId == b.Id).ExecuteDeleteAsync();
                await db.Restaurants.Where(r => r.Id == a.Id || r.Id == b.Id).ExecuteDeleteAsync();
                await db.Users.Where(u => u.Id == admin.Id || u.Id == waiter.Id).ExecuteDeleteAsync();
            }
        }
    }
}
