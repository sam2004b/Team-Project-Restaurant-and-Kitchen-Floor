using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Controllers;
using Restaurant.Api.Data;
using Restaurant.Api.Dtos.Reports;
using Restaurant.Api.Models;
using Restaurant.Api.Security;

namespace Restaurant.Api.Tests;

public sealed class PreparationAnalyticsTests
{
    private static readonly DateOnly Day = new(2026, 12, 20);
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tomsk");
    private static readonly DateTime Midnight = new(2026, 12, 19, 17, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task InMemoryAnalyticsHandlesRangesFiltersAndInvalidMeasurements()
    {
        await using var db = new RestaurantDbContext(new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var fixture = await SeedAsync(db);
        await VerifyAsync(db, fixture);

        // Relational check constraints normally prevent corrupt timestamps.
        // InMemory lets us verify defensive behavior for inconsistent legacy data.
        db.OrderItems.Add(new RestaurantOrderItem
        {
            OrderId = fixture.OrderId, KitchenSubmissionId = fixture.SubmissionId,
            DishId = fixture.SoupId, DishNameSnapshot = "Soup",
            UnitPriceSnapshot = 10, Quantity = 1, SequenceNumber = 100,
            PreparationStatus = DishPreparationStates.Ready,
            CreatedAtUtc = Midnight.AddHours(16),
            PreparationStartedAtUtc = null, ReadyAtUtc = Midnight.AddHours(16)
        });
        db.OrderItems.Add(new RestaurantOrderItem
        {
            OrderId = fixture.OrderId, KitchenSubmissionId = fixture.SubmissionId,
            DishId = fixture.SoupId, DishNameSnapshot = "Soup",
            UnitPriceSnapshot = 10, Quantity = 1, SequenceNumber = 101,
            PreparationStatus = DishPreparationStates.Ready,
            CreatedAtUtc = Midnight.AddHours(16),
            PreparationStartedAtUtc = Midnight.AddHours(16),
            ReadyAtUtc = Midnight.AddHours(15)
        });
        await db.SaveChangesAsync();
        var report = await db.ReadPreparationAnalyticsAsync(fixture.RestaurantId, Day, Day, Zone);
        Assert.Equal(10, report.Totals.RecordCount);
        Assert.Equal(2, report.Totals.InvalidCount);
        Assert.Equal(6, report.Totals.SampleCount);
        Assert.Equal(150d, report.Totals.AverageDurationSeconds);
    }

    [DailyReportingPostgresFact]
    public async Task PostgresAnalyticsTranslatesAndUsesRestaurantLocalBoundaries()
    {
        await using var db = new RestaurantDbContext(new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("REPORTING_TEST_DB")!).Options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var fixture = await SeedAsync(db);
        await VerifyAsync(db, fixture);
        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task ControllerChecksRoleMembershipAndRestaurantAndValidatesInput()
    {
        await using var db = new RestaurantDbContext(new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var f = await SeedAsync(db);
        PreparationAnalyticsController Controller(StaffMembership member, int? forgedRestaurant = null)
        {
            var http = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, member.UserId),
                    new Claim(ClaimTypes.Role, member.Role),
                    new Claim(StaffSessionClaims.RestaurantId, (forgedRestaurant ?? member.RestaurantId).ToString()),
                    new Claim(StaffSessionClaims.MembershipId, member.Id.ToString())
                }, "Test"))
            };
            // A client-supplied restaurantId is not bound by the endpoint.
            http.Request.QueryString = new QueryString($"?restaurantId={f.ForeignAdmin.RestaurantId}");
            return new PreparationAnalyticsController(db)
            {
                ControllerContext = new ControllerContext { HttpContext = http }
            };
        }

        Assert.Equal(StaffRoleNames.Administrator,
            Assert.IsType<AuthorizeAttribute>(Assert.Single(typeof(PreparationAnalyticsController)
                .GetCustomAttributes(typeof(AuthorizeAttribute), true))).Roles);
        var admin = Controller(f.Admin);
        var result = Assert.IsType<OkObjectResult>(await admin.Get(Day, Day));
        var report = Assert.IsType<PreparationAnalyticsResponse>(result.Value);
        Assert.Equal(f.RestaurantId, report.RestaurantId);
        Assert.Equal(6, report.Totals.SampleCount);
        Assert.IsType<ForbidResult>(await Controller(f.Waiter).Get(Day, Day));
        Assert.IsType<ForbidResult>(await Controller(f.Admin, f.ForeignAdmin.RestaurantId).Get(Day, Day));
        var foreign = Assert.IsType<PreparationAnalyticsResponse>(
            Assert.IsType<OkObjectResult>(await Controller(f.ForeignAdmin).Get(Day, Day)).Value);
        Assert.Equal(1, foreign.Totals.SampleCount);
        Assert.IsType<BadRequestObjectResult>(await admin.Get(null, Day));
        Assert.IsType<BadRequestObjectResult>(await admin.Get(Day.AddDays(1), Day));
        Assert.IsType<BadRequestObjectResult>(await admin.Get(Day, Day, stationId: 0));
        Assert.IsType<BadRequestObjectResult>(await admin.Get(Day, Day, shift: "Lunch"));
        Assert.IsType<BadRequestObjectResult>(await admin.Get(Day, Day, stationId: f.HotId, unassignedOnly: true));
        var filtered = Assert.IsType<PreparationAnalyticsResponse>(
            Assert.IsType<OkObjectResult>(await admin.Get(Day, Day, stationId: f.ForeignStationId)).Value);
        Assert.Empty(filtered.ByStation);

        var anonymous = new PreparationAnalyticsController(db)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        Assert.IsType<UnauthorizedResult>(await anonymous.Get(Day, Day));

        var restaurant = await db.Restaurants.FindAsync(f.RestaurantId);
        restaurant!.TimeZoneId = "Invalid/Zone";
        await db.SaveChangesAsync();
        Assert.IsType<ConflictObjectResult>(await admin.Get(Day, Day));
        restaurant.TimeZoneId = null;
        await db.SaveChangesAsync();
        Assert.IsType<ConflictObjectResult>(await admin.Get(Day, Day));
    }

    [Fact]
    public async Task RestaurantLocalBoundsRespectDaylightSavingTime()
    {
        await using var db = new RestaurantDbContext(new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
        var spring = await db.ReadPreparationAnalyticsAsync(1, new DateOnly(2026, 3, 29),
            new DateOnly(2026, 3, 29), berlin);
        var autumn = await db.ReadPreparationAnalyticsAsync(1, new DateOnly(2026, 10, 25),
            new DateOnly(2026, 10, 25), berlin);
        Assert.Equal(23, (spring.EndUtc - spring.StartUtc).TotalHours);
        Assert.Equal(25, (autumn.EndUtc - autumn.StartUtc).TotalHours);
    }

    private static async Task VerifyAsync(RestaurantDbContext db, Fixture f)
    {
        var report = await db.ReadPreparationAnalyticsAsync(f.RestaurantId, Day, Day, Zone);
        Assert.Equal(Midnight, report.StartUtc);
        Assert.Equal(Midnight.AddDays(1), report.EndUtc);
        Assert.Equal(8, report.Totals.RecordCount);
        Assert.Equal(6, report.Totals.SampleCount);
        Assert.Equal(1, report.Totals.NotStartedCount);
        Assert.Equal(1, report.Totals.InProgressCount);
        Assert.Equal(0, report.Totals.InvalidCount);
        Assert.Equal(900d, report.Totals.TotalDurationSeconds);
        Assert.Equal(150d, report.Totals.AverageDurationSeconds);
        var hot = Assert.Single(report.ByStation.Where(s => s.StationId == f.HotId));
        Assert.Equal(4, hot.Metrics.RecordCount);
        Assert.Equal(3, hot.Metrics.SampleCount);
        Assert.Equal(120d, hot.Metrics.AverageDurationSeconds);
        var cold = Assert.Single(report.ByStation.Where(s => s.StationId == f.ColdId));
        Assert.Equal(3, cold.Metrics.RecordCount);
        Assert.Equal(270d, cold.Metrics.AverageDurationSeconds);
        var unassigned = Assert.Single(report.ByStation.Where(s => s.StationId == null));
        Assert.Equal("Unassigned", unassigned.StationName);
        Assert.Equal(1, unassigned.Metrics.SampleCount);
        Assert.Equal(0d, unassigned.Metrics.AverageDurationSeconds);
        Assert.Equal(3, report.ByDish.Count);
        var soup = Assert.Single(report.ByDish.Where(d => d.DishId == f.SoupId));
        Assert.Equal(3, soup.Metrics.SampleCount);
        Assert.Equal(120d, soup.Metrics.AverageDurationSeconds);
        Assert.Equal(4, Assert.Single(report.ByShift.Where(s => s.Shift == "Night")).Metrics.SampleCount);
        Assert.Equal(1, Assert.Single(report.ByShift.Where(s => s.Shift == "Day")).Metrics.SampleCount);
        Assert.Equal(1, Assert.Single(report.ByShift.Where(s => s.Shift == "Evening")).Metrics.SampleCount);
        Assert.Equal(report.Totals.SampleCount, report.ByStation.Sum(s => s.Metrics.SampleCount));
        Assert.Equal(report.Totals.SampleCount, report.ByDish.Sum(s => s.Metrics.SampleCount));
        Assert.Equal(report.Totals.SampleCount, report.ByShift.Sum(s => s.Metrics.SampleCount));

        var filtered = await db.ReadPreparationAnalyticsAsync(f.RestaurantId, Day, Day, Zone,
            stationId: f.HotId, dishId: f.SoupId, shift: "Night");
        Assert.Equal(2, filtered.Totals.SampleCount);
        Assert.Equal(90d, filtered.Totals.AverageDurationSeconds);
        var unmapped = await db.ReadPreparationAnalyticsAsync(f.RestaurantId, Day, Day, Zone, unassignedOnly: true);
        Assert.Equal(1, unmapped.Totals.SampleCount);
        var next = await db.ReadPreparationAnalyticsAsync(f.RestaurantId, Day.AddDays(1), Day.AddDays(1), Zone);
        Assert.Equal(1, next.Totals.SampleCount);
        var multiple = await db.ReadPreparationAnalyticsAsync(f.RestaurantId, Day, Day.AddDays(1), Zone);
        Assert.Equal(7, multiple.Totals.SampleCount);
        var empty = await db.ReadPreparationAnalyticsAsync(f.RestaurantId, Day.AddDays(2), Day.AddDays(2), Zone);
        Assert.Equal(0, empty.Totals.SampleCount);
        Assert.Null(empty.Totals.AverageDurationSeconds);
        Assert.Empty(empty.ByStation);
        Assert.Empty(empty.ByDish);
        Assert.Empty(empty.ByShift);
        var foreign = await db.ReadPreparationAnalyticsAsync(f.ForeignAdmin.RestaurantId, Day, Day, Zone);
        Assert.Equal(1, foreign.Totals.SampleCount);
        Assert.Equal(f.ForeignStationId, Assert.Single(foreign.ByStation).StationId);
    }

    private sealed record Fixture(int RestaurantId, int HotId, int ColdId, int ForeignStationId, int SoupId,
        int OrderId, int SubmissionId, StaffMembership Admin, StaffMembership Waiter, StaffMembership ForeignAdmin);

    private static async Task<Fixture> SeedAsync(RestaurantDbContext db)
    {
        var a = new RestaurantAccount { Name = Guid.NewGuid().ToString(), Address = "A", TimeZoneId = Zone.Id };
        var b = new RestaurantAccount { Name = Guid.NewGuid().ToString(), Address = "B", TimeZoneId = Zone.Id };
        db.Restaurants.AddRange(a, b);
        await db.SaveChangesAsync();
        StaffMembership Member(int restaurantId, string role)
        {
            var user = new IdentityUser { Id = Guid.NewGuid().ToString() };
            db.Users.Add(user);
            return new StaffMembership { RestaurantId = restaurantId, UserId = user.Id, Role = role };
        }
        var admin = Member(a.Id, StaffRoleNames.Administrator);
        var waiter = Member(a.Id, StaffRoleNames.Waiter);
        var foreignAdmin = Member(b.Id, StaffRoleNames.Administrator);
        var foreignWaiter = Member(b.Id, StaffRoleNames.Waiter);
        db.StaffMemberships.AddRange(admin, waiter, foreignAdmin, foreignWaiter);
        var hot = new KitchenStation { RestaurantId = a.Id, Name = "Hot" };
        var cold = new KitchenStation { RestaurantId = a.Id, Name = "Cold" };
        var foreign = new KitchenStation { RestaurantId = b.Id, Name = "Hot" };
        db.KitchenStations.AddRange(hot, cold, foreign);
        var soup = new Dish { Name = "Soup", Price = 10, Category = "Test" };
        var salad = new Dish { Name = "Salad", Price = 10, Category = "Test" };
        var other = new Dish { Name = "Unassigned dish", Price = 10, Category = "Test" };
        db.Dishes.AddRange(soup, salad, other);
        await db.SaveChangesAsync();
        db.DishKitchenStationAssignments.AddRange(
            new DishKitchenStationAssignment { RestaurantId = a.Id, DishId = soup.Id, KitchenStationId = hot.Id },
            new DishKitchenStationAssignment { RestaurantId = a.Id, DishId = salad.Id, KitchenStationId = cold.Id },
            new DishKitchenStationAssignment { RestaurantId = b.Id, DishId = soup.Id, KitchenStationId = foreign.Id });
        RestaurantOrder Order(StaffMembership owner) => new()
        {
            RestaurantId = owner.RestaurantId, CreatedByStaffMembershipId = owner.Id,
            OrderType = RestaurantOrderTypes.Takeaway, Status = RestaurantOrderStates.Sent,
            CreatedAtUtc = Midnight.AddDays(-1), SentAtUtc = Midnight.AddDays(-1)
        };
        var order = Order(waiter);
        var foreignOrder = Order(foreignWaiter);
        db.Orders.AddRange(order, foreignOrder);
        await db.SaveChangesAsync();
        KitchenSubmission Batch(RestaurantOrder o) => new()
        {
            RestaurantId = o.RestaurantId, OrderId = o.Id, SequenceNumber = 1,
            SentAtUtc = o.CreatedAtUtc
        };
        var batch = Batch(order);
        var foreignBatch = Batch(foreignOrder);
        db.KitchenSubmissions.AddRange(batch, foreignBatch);
        await db.SaveChangesAsync();

        RestaurantOrderItem Line(KitchenSubmission s, Dish dish, int seq,
            DateTime reference, int? seconds, string state = DishPreparationStates.Ready) => new()
        {
            OrderId = s.OrderId, KitchenSubmissionId = s.Id, DishId = dish.Id,
            DishNameSnapshot = dish.Name, UnitPriceSnapshot = dish.Price, Quantity = 3,
            SequenceNumber = seq, CreatedAtUtc = reference, PreparationStatus = state,
            PreparationStartedAtUtc = state == DishPreparationStates.Pending ? null : reference,
            ReadyAtUtc = seconds.HasValue ? reference.AddSeconds(seconds.Value) : null
        };
        var draft = Line(batch, soup, 11, Midnight.AddHours(1), null, DishPreparationStates.Pending);
        draft.KitchenSubmissionId = null;
        db.OrderItems.AddRange(
            Line(batch, soup, 1, Midnight, 60),
            Line(batch, soup, 2, Midnight.AddHours(6).AddSeconds(-1), 120),
            Line(batch, soup, 3, Midnight.AddHours(6), 180),
            Line(batch, salad, 4, Midnight.AddHours(14), 240),
            Line(batch, salad, 5, Midnight.AddHours(22), 300),
            Line(batch, other, 6, Midnight.AddHours(22.5), 0),
            Line(batch, soup, 7, Midnight.AddHours(12), null, DishPreparationStates.Pending),
            Line(batch, salad, 8, Midnight.AddHours(14.5), null, DishPreparationStates.Preparing),
            Line(batch, soup, 9, Midnight.AddSeconds(-1), 60),
            Line(batch, soup, 10, Midnight.AddDays(1), 60),
            draft,
            Line(foreignBatch, soup, 1, Midnight, 600));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return new Fixture(a.Id, hot.Id, cold.Id, foreign.Id, soup.Id, order.Id, batch.Id,
            admin, waiter, foreignAdmin);
    }
}
