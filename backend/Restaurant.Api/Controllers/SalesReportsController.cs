using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Restaurant.Api.Data;
using Restaurant.Api.Models;
using Restaurant.Api.Security;

namespace Restaurant.Api.Controllers;

[ApiController]
[Authorize(Roles = StaffRoleNames.Administrator)]
[Route("reports")]
public sealed class SalesReportsController(RestaurantDbContext db) : ControllerBase
{
    [HttpGet]
    public IActionResult List()
    {
        return Ok(new[]
        {
            new AvailableReport("performance", "Sales and revenue performance",
                "/reports/performance?fromDate=YYYY-MM-DD&throughDate=YYYY-MM-DD"),
            new AvailableReport("best-selling-dishes", "Best-selling dishes",
                "/reports/best-selling-dishes?fromDate=YYYY-MM-DD&throughDate=YYYY-MM-DD"),
            new AvailableReport("lunch-revenue", "Lunch versus non-lunch revenue",
                "/reports/lunch-revenue?fromDate=YYYY-MM-DD&throughDate=YYYY-MM-DD")
        });
    }

    [HttpGet("best-selling-dishes")]
    public async Task<IActionResult> BestSellingDishes(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? throughDate,
        CancellationToken ct = default)
    {
        var validation = ValidatePeriod(fromDate, throughDate);
        if (validation is not null)
            return validation;

        var read = await ReadReportAsync(fromDate!.Value, throughDate!.Value, ct);
        if (read.Error is not null)
            return read.Error;

        var ranked = RankDishes(read.Report!.Dishes);
        return Ok(new BestSellingDishesResponse(
            read.Report.FromDate, read.Report.ThroughDate, read.Report.TimeZoneId, ranked));
    }

    [HttpGet("performance")]
    public async Task<IActionResult> Performance(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? throughDate,
        CancellationToken ct = default)
    {
        var validation = ValidatePeriod(fromDate, throughDate);
        if (validation is not null)
            return validation;

        var read = await ReadReportAsync(fromDate!.Value, throughDate!.Value, ct);
        if (read.Error is not null)
            return read.Error;

        var report = read.Report!;
        return Ok(new SalesPerformanceResponse(
            report.FromDate,
            report.ThroughDate,
            report.TimeZoneId,
            report.RevenueByCurrency,
            report.CompletedRevenueByCurrency,
            report.OrderCount,
            RankDishes(report.Dishes)));
    }

    [HttpGet("lunch-revenue")]
    public async Task<IActionResult> LunchRevenue(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? throughDate,
        CancellationToken ct = default)
    {
        var validation = ValidatePeriod(fromDate, throughDate);
        if (validation is not null) return validation;

        var restaurantId = int.Parse(User.FindFirstValue(StaffSessionClaims.RestaurantId)!);
        // Keep the time zone, line weights and payment entries on one snapshot.
        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct)
            : null;
        var restaurant = await db.Restaurants.AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == restaurantId, ct);
        if (restaurant is null) return NotFound(new { error = "Restaurant not found." });
        if (string.IsNullOrWhiteSpace(restaurant.TimeZoneId))
            return Conflict(new { error = "Configure the restaurant time zone before requesting sales reports." });

        TimeZoneInfo zone;
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById(restaurant.TimeZoneId);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return Conflict(new { error = "The restaurant has an invalid time zone configuration." });
        }

        var report = await db.ReadLunchRevenueAsync(restaurantId,
            fromDate!.Value, throughDate!.Value, zone, ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return Ok(report);
    }

    private IActionResult? ValidatePeriod(DateOnly? fromDate, DateOnly? throughDate)
    {
        if (!fromDate.HasValue || !throughDate.HasValue)
            return BadRequest(new { error = "Both fromDate and throughDate are required (yyyy-MM-dd)." });
        if (throughDate.Value < fromDate.Value || throughDate.Value == DateOnly.MaxValue)
            return BadRequest(new { error = "throughDate must be on or after fromDate and must allow the next-day boundary." });
        if (!int.TryParse(User.FindFirstValue(StaffSessionClaims.RestaurantId), out var restaurantId) ||
            restaurantId <= 0)
            return Unauthorized();
        return null;
    }

    private async Task<(SalesReportResult? Report, IActionResult? Error)> ReadReportAsync(
        DateOnly fromDate, DateOnly throughDate, CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(StaffSessionClaims.RestaurantId), out var restaurantId) ||
            restaurantId <= 0)
            return (null, Unauthorized());

        var restaurant = await db.Restaurants.AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == restaurantId, ct);
        if (restaurant is null)
            return (null, NotFound(new { error = "Restaurant not found." }));
        if (string.IsNullOrWhiteSpace(restaurant.TimeZoneId))
            return (null, Conflict(new { error = "Configure the restaurant time zone before requesting sales reports." }));

        try
        {
            // Keep the cash, completed-sales, dish-sales and order-count reads on
            // one PostgreSQL snapshot so the performance totals reconcile.
            IDbContextTransaction? transaction = null;
            if (db.Database.IsRelational())
                transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);

            try
            {
                var report = await db.ReadSalesReportAsync(restaurantId, fromDate, throughDate, ct);
                var count = await db.DailyOrdersQuery(restaurantId, report.StartUtc, report.EndUtc)
                    .CountAsync(ct);
                if (transaction is not null)
                    await transaction.CommitAsync(ct);

                return (new SalesReportResult(report, count), null);
            }
            finally
            {
                if (transaction is not null)
                    await transaction.DisposeAsync();
            }
        }
        catch (TimeZoneNotFoundException)
        {
            return (null, Conflict(new { error = "The restaurant has an invalid time zone configuration." }));
        }
        catch (InvalidTimeZoneException)
        {
            return (null, Conflict(new { error = "The restaurant has an invalid time zone configuration." }));
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("time zone", StringComparison.OrdinalIgnoreCase))
        {
            return (null, Conflict(new { error = "The restaurant has an invalid time zone configuration." }));
        }
    }

    private static IReadOnlyList<RankedDishSales> RankDishes(IReadOnlyList<DishSales> dishes)
    {
        var result = new List<RankedDishSales>(dishes.Count);
        foreach (var currencyGroup in dishes.GroupBy(d => d.CurrencyCode, StringComparer.Ordinal))
        {
            var ordered = currencyGroup
                .OrderByDescending(d => d.UnitsSold)
                .ThenBy(d => d.DishId)
                .ToArray();

            long? previousUnits = null;
            var currentRank = 0;
            for (var index = 0; index < ordered.Length; index++)
            {
                if (previousUnits != ordered[index].UnitsSold)
                    currentRank = index + 1;
                previousUnits = ordered[index].UnitsSold;
                var dish = ordered[index];
                result.Add(new RankedDishSales(currentRank, dish.DishId, dish.DishName,
                    dish.CurrencyCode, dish.UnitsSold, dish.GrossSales));
            }
        }

        return result.OrderBy(d => d.CurrencyCode, StringComparer.Ordinal)
            .ThenBy(d => d.Rank)
            .ThenBy(d => d.DishId)
            .ToArray();
    }
}

public sealed record AvailableReport(string Key, string Name, string Endpoint);
public sealed record RankedDishSales(int Rank, int DishId, string DishName,
    string CurrencyCode, long UnitsSold, decimal GrossSales);
public sealed record BestSellingDishesResponse(DateOnly FromDate, DateOnly ThroughDate,
    string TimeZoneId, IReadOnlyList<RankedDishSales> Dishes);
public sealed record SalesPerformanceResponse(DateOnly FromDate, DateOnly ThroughDate,
    string TimeZoneId, IReadOnlyList<DailyRevenue> RevenueByCurrency,
    IReadOnlyList<DailyRevenue> CompletedRevenueByCurrency, int OrderCount,
    IReadOnlyList<RankedDishSales> BestSellingDishes);
internal sealed record SalesReportResult(SalesPeriodReport Sales, int OrderCount)
{
    public DateOnly FromDate => Sales.FromDate;
    public DateOnly ThroughDate => Sales.ThroughDate;
    public string TimeZoneId => Sales.TimeZoneId;
    public DateTime StartUtc => Sales.StartUtc;
    public DateTime EndUtc => Sales.EndUtc;
    public IReadOnlyList<DailyRevenue> RevenueByCurrency => Sales.RevenueByCurrency;
    public IReadOnlyList<DailyRevenue> CompletedRevenueByCurrency => Sales.CompletedRevenueByCurrency;
    public IReadOnlyList<DishSales> Dishes => Sales.Dishes;
}
