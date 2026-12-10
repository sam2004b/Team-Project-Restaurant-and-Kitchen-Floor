using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Data;
using Restaurant.Api.Models;
using Restaurant.Api.Security;

namespace Restaurant.Api.Controllers;

[ApiController]
[Authorize(Roles = StaffRoleNames.Administrator)]
[Route("reports")]
public sealed class DailyReportsController(RestaurantDbContext db) : ControllerBase
{
    [HttpGet("daily-revenue")]
    public async Task<IActionResult> DailyRevenue(
        [FromQuery] DateOnly? date,
        CancellationToken ct = default)
    {
        if (!date.HasValue)
            return BadRequest(new { error = "The date query parameter is required (yyyy-MM-dd)." });

        var reportResult = await ReadReportAsync(date.Value, ct);
        if (reportResult.Error is not null)
            return reportResult.Error;

        var report = reportResult.Report!;
        // Currency totals must remain separate: the database has no exchange-rate
        // contract, so summing different currencies would produce a false total.
        return Ok(new DailyRevenueResponse(
            report.LocalDate,
            report.TimeZoneId,
            report.RevenueByCurrency
                .Select(x => new DailyRevenueAmount(x.CurrencyCode, x.Revenue))
                .ToArray()));
    }

    [HttpGet("order-count")]
    public async Task<IActionResult> OrderCount(
        [FromQuery] DateOnly? date,
        CancellationToken ct = default)
    {
        if (!date.HasValue)
            return BadRequest(new { error = "The date query parameter is required (yyyy-MM-dd)." });

        var reportResult = await ReadReportAsync(date.Value, ct);
        if (reportResult.Error is not null)
            return reportResult.Error;

        var report = reportResult.Report!;
        return Ok(new DailyOrderCountResponse(report.LocalDate, report.TimeZoneId, report.OrderCount));
    }

    private async Task<(DailyRestaurantReport? Report, IActionResult? Error)> ReadReportAsync(
        DateOnly date,
        CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(StaffSessionClaims.RestaurantId), out var restaurantId) ||
            restaurantId <= 0)
            return (null, Unauthorized());

        var restaurant = await db.Restaurants.AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == restaurantId, ct);
        if (restaurant is null)
            return (null, NotFound(new { error = "Restaurant not found." }));

        if (string.IsNullOrWhiteSpace(restaurant.TimeZoneId))
            return (null, Conflict(new { error = "Configure the restaurant time zone before requesting daily reports." }));

        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(restaurant.TimeZoneId);
            var report = await db.ReadDailyReportAsync(restaurantId, date, ct);
            return (report, null);
        }
        catch (TimeZoneNotFoundException)
        {
            return (null, Conflict(new { error = "The restaurant has an invalid time zone configuration." }));
        }
        catch (InvalidTimeZoneException)
        {
            return (null, Conflict(new { error = "The restaurant has an invalid time zone configuration." }));
        }
    }
}

public sealed record DailyRevenueAmount(string CurrencyCode, decimal Amount);
public sealed record DailyRevenueResponse(
    DateOnly Date,
    string TimeZoneId,
    IReadOnlyList<DailyRevenueAmount> RevenueByCurrency);
public sealed record DailyOrderCountResponse(DateOnly Date, string TimeZoneId, int OrderCount);
