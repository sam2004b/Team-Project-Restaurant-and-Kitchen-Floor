using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Restaurant.Api.Controllers;
using Restaurant.Api.Data;
using Restaurant.Api.Dtos.Orders;
using Restaurant.Api.Models;
using Restaurant.Api.Security;
using Restaurant.Api.Services.Administration;
using Restaurant.Api.Services.Orders;

namespace Restaurant.Api.Tests;

public sealed class CookScopePostgresFactAttribute : FactAttribute
{
    public CookScopePostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("COOK_SCOPE_TEST_DB")))
            Skip = "Set COOK_SCOPE_TEST_DB to a dedicated migrated PostgreSQL database.";
    }
}

public sealed class CookStationScopeTests
{
    [Fact]
    public async Task CookFeedAndActionsAreScopedToAuthenticatedMembership()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<RestaurantDbContext>(o => o.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        services.AddIdentityCore<IdentityUser>().AddEntityFrameworkStores<RestaurantDbContext>();
        services.AddScoped<RestaurantAccessService>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RestaurantDbContext>();
        var access = scope.ServiceProvider.GetRequiredService<RestaurantAccessService>();
        var f = await SeedAsync(db);
        await VerifyFeedsAsync(db, f);

        KitchenOrdersController Controller(StaffMembership member, int? forgedMembership = null)
        {
            var http = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, member.UserId),
                    new Claim(ClaimTypes.Role, member.Role),
                    new Claim(StaffSessionClaims.RestaurantId, member.RestaurantId.ToString()),
                    new Claim(StaffSessionClaims.MembershipId, (forgedMembership ?? member.Id).ToString())
                }, "Test"))
            };
            // A query-string station override is deliberately not a controller parameter.
            http.Request.QueryString = new QueryString($"?stationId={f.ColdStation.Id}&kitchenStationId={f.ColdStation.Id}");
            return new KitchenOrdersController(access, new OrderDetailsQueryService(db), db, new NoOpNotifier())
            {
                ControllerContext = new ControllerContext { HttpContext = http }
            };
        }

        var hot = Controller(f.HotCook);
        var list = Assert.IsType<OkObjectResult>(await hot.Submissions(default));
        var ticket = Assert.Single(Assert.IsType<List<KitchenSubmissionDto>>(list.Value));
        Assert.Equal(f.HotLine.Id, Assert.Single(ticket.Items).Id);
        Assert.IsType<NotFoundResult>(await hot.Details(f.ForeignLine.OrderId, default));
        Assert.IsType<ForbidResult>(await Controller(f.HotCook, f.ColdCook.Id).List(default));
        Assert.IsType<ForbidResult>(await Controller(f.Waiter).List(default));

        var update = new KitchenOrdersController.UpdateKitchenItemStatusRequest { Status = "Preparing" };
        Assert.IsType<NotFoundResult>(await hot.UpdateItemStatus(f.ColdLine.Id, update, default));
        Assert.IsType<NotFoundResult>(await hot.UpdateItemStatus(f.ForeignLine.Id, update, default));
        Assert.IsType<NotFoundResult>(await Controller(f.UnassignedCook).UpdateItemStatus(f.HotLine.Id, update, default));
        Assert.IsType<OkObjectResult>(await hot.UpdateItemStatus(f.HotLine.Id, update, default));
        Assert.Equal(DishPreparationStates.Preparing,
            (await db.OrderItems.FindAsync(f.HotLine.Id))!.PreparationStatus);
        Assert.Equal(DishPreparationStates.Pending,
            (await db.OrderItems.FindAsync(f.ColdLine.Id))!.PreparationStatus);
    }

    [CookScopePostgresFact]
    public async Task PostgresCookScopeTranslatesAndPreservesRestaurantIsolation()
    {
        var options = new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("COOK_SCOPE_TEST_DB")!).Options;
        await using var db = new RestaurantDbContext(options);
        await using var tx = await db.Database.BeginTransactionAsync();
        var f = await SeedAsync(db);
        await VerifyFeedsAsync(db, f);
        // Composite foreign keys also reject forged cross-restaurant station IDs.
        db.CookStationAssignments.Add(new CookStationAssignment
        {
            RestaurantId = f.HotCook.RestaurantId, StaffMembershipId = f.UnassignedCook.Id,
            KitchenStationId = f.ForeignStation.Id
        });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal("23503", Assert.IsType<Npgsql.PostgresException>(error.InnerException).SqlState);
        await tx.RollbackAsync();
    }

    private static async Task VerifyFeedsAsync(RestaurantDbContext db, Fixture f)
    {
        var query = new OrderDetailsQueryService(db);
        var restaurantId = f.HotCook.RestaurantId;
        var hot = Assert.Single(await query.GetCookFeedAsync(restaurantId, f.HotCook.Id));
        Assert.Equal(f.HotLine.Id, Assert.Single(hot.Items).Id);
        var cold = Assert.Single(await query.GetCookFeedAsync(restaurantId, f.ColdCook.Id));
        Assert.Equal(f.ColdLine.Id, Assert.Single(cold.Items).Id);
        Assert.Empty(await query.GetCookFeedAsync(restaurantId, f.UnassignedCook.Id));
        Assert.Empty(await query.GetCookFeedAsync(f.ForeignCook.RestaurantId, f.HotCook.Id));
        Assert.Null(await query.GetCookOrderAsync(restaurantId, f.HotCook.Id, f.ForeignLine.OrderId));
        var detail = await query.GetCookOrderAsync(restaurantId, f.HotCook.Id, f.HotLine.OrderId);
        Assert.Equal(f.HotLine.Id, Assert.Single(detail!.Items).Id);
        var batch = Assert.Single(await query.GetCookSubmissionsAsync(restaurantId, f.ColdCook.Id, f.ColdLine.OrderId));
        Assert.Equal(f.ColdLine.Id, Assert.Single(batch.Items).Id);
        Assert.Equal(3, Assert.Single(await query.GetKitchenSubmissionsAsync(restaurantId)).Items.Count);

        // A disabled station fails closed, and reassignment is read on the next request.
        var station = await db.KitchenStations.FindAsync(f.ColdStation.Id);
        station!.IsActive = false;
        await db.SaveChangesAsync();
        Assert.Empty(await query.GetCookFeedAsync(restaurantId, f.ColdCook.Id));
        station.IsActive = true;
        await db.SaveChangesAsync();

        var assignment = await db.CookStationAssignments.FindAsync(restaurantId, f.HotCook.Id);
        var originalStation = assignment!.KitchenStationId;
        assignment.KitchenStationId = station.Id;
        await db.SaveChangesAsync();
        Assert.Equal(f.ColdLine.Id,
            Assert.Single(Assert.Single(await query.GetCookFeedAsync(restaurantId, f.HotCook.Id)).Items).Id);
        assignment.KitchenStationId = originalStation;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }

    private sealed record Fixture(StaffMembership HotCook, StaffMembership ColdCook,
        StaffMembership UnassignedCook, StaffMembership ForeignCook, StaffMembership Waiter,
        KitchenStation ColdStation, KitchenStation ForeignStation,
        RestaurantOrderItem HotLine, RestaurantOrderItem ColdLine, RestaurantOrderItem ForeignLine);

    private static async Task<Fixture> SeedAsync(RestaurantDbContext db)
    {
        var a = new RestaurantAccount { Name = Guid.NewGuid().ToString(), Address = "A" };
        var b = new RestaurantAccount { Name = Guid.NewGuid().ToString(), Address = "B" };
        db.Restaurants.AddRange(a, b);
        await db.SaveChangesAsync();
        StaffMembership Member(int restaurantId, string role)
        {
            var user = new IdentityUser { Id = Guid.NewGuid().ToString() };
            db.Users.Add(user);
            return new StaffMembership { RestaurantId = restaurantId, UserId = user.Id, Role = role };
        }
        var hotCook = Member(a.Id, StaffRoleNames.Chef);
        var coldCook = Member(a.Id, StaffRoleNames.Chef);
        var unassigned = Member(a.Id, StaffRoleNames.Chef);
        var foreignCook = Member(b.Id, StaffRoleNames.Chef);
        var waiter = Member(a.Id, StaffRoleNames.Waiter);
        var foreignWaiter = Member(b.Id, StaffRoleNames.Waiter);
        db.StaffMemberships.AddRange(hotCook, coldCook, unassigned, foreignCook, waiter, foreignWaiter);
        var hot = new KitchenStation { RestaurantId = a.Id, Name = "Hot" };
        var cold = new KitchenStation { RestaurantId = a.Id, Name = "Cold" };
        var other = new KitchenStation { RestaurantId = b.Id, Name = "Hot" };
        db.KitchenStations.AddRange(hot, cold, other);
        var soup = new Dish { Name = "Soup", Price = 10, Category = "Test" };
        var salad = new Dish { Name = "Salad", Price = 10, Category = "Test" };
        var unmapped = new Dish { Name = "Unmapped", Price = 10, Category = "Test" };
        db.Dishes.AddRange(soup, salad, unmapped);
        await db.SaveChangesAsync();
        db.CookStationAssignments.AddRange(
            new CookStationAssignment { RestaurantId = a.Id, StaffMembershipId = hotCook.Id, KitchenStationId = hot.Id },
            new CookStationAssignment { RestaurantId = a.Id, StaffMembershipId = coldCook.Id, KitchenStationId = cold.Id },
            new CookStationAssignment { RestaurantId = b.Id, StaffMembershipId = foreignCook.Id, KitchenStationId = other.Id });
        db.DishKitchenStationAssignments.AddRange(
            new DishKitchenStationAssignment { RestaurantId = a.Id, DishId = soup.Id, KitchenStationId = hot.Id },
            new DishKitchenStationAssignment { RestaurantId = a.Id, DishId = salad.Id, KitchenStationId = cold.Id },
            new DishKitchenStationAssignment { RestaurantId = b.Id, DishId = soup.Id, KitchenStationId = other.Id });
        var now = DateTime.UtcNow;
        RestaurantOrder Order(StaffMembership member) => new()
        {
            RestaurantId = member.RestaurantId, CreatedByStaffMembershipId = member.Id,
            OrderType = RestaurantOrderTypes.Takeaway, Status = RestaurantOrderStates.Sent,
            CreatedAtUtc = now, SentAtUtc = now
        };
        var order = Order(waiter);
        var foreignOrder = Order(foreignWaiter);
        db.Orders.AddRange(order, foreignOrder);
        await db.SaveChangesAsync();
        KitchenSubmission Submission(RestaurantOrder o) => new()
        {
            RestaurantId = o.RestaurantId, OrderId = o.Id, SequenceNumber = 1, SentAtUtc = now
        };
        var batch = Submission(order);
        var foreignBatch = Submission(foreignOrder);
        db.KitchenSubmissions.AddRange(batch, foreignBatch);
        await db.SaveChangesAsync();
        RestaurantOrderItem Line(RestaurantOrder o, KitchenSubmission? s, Dish d, int seq) => new()
        {
            OrderId = o.Id, KitchenSubmissionId = s?.Id, DishId = d.Id, SequenceNumber = seq,
            DishNameSnapshot = d.Name, UnitPriceSnapshot = d.Price, Quantity = 1, CreatedAtUtc = now
        };
        var hotLine = Line(order, batch, soup, 1);
        var coldLine = Line(order, batch, salad, 2);
        var foreignLine = Line(foreignOrder, foreignBatch, soup, 1);
        db.OrderItems.AddRange(hotLine, coldLine, foreignLine,
            Line(order, batch, unmapped, 3), Line(order, null, soup, 4));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return new Fixture(hotCook, coldCook, unassigned, foreignCook, waiter, cold, other,
            hotLine, coldLine, foreignLine);
    }

    private sealed class NoOpNotifier : IKitchenUpdateNotifier
    {
        public Task NotifyKitchenChangedAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
