using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Data;
using Restaurant.Api.Models;
using Restaurant.Api.Security;

namespace Restaurant.Api.Controllers;

/// <summary>Server-side comparisons by station, dish and restaurant-local shift.</summary>
[ApiController]
[Authorize(Roles = StaffRoleNames.Administrator)]
[Route("reports/preparation-times/analytics")]
public sealed class PreparationAnalyticsController(RestaurantDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? throughDate,
        [FromQuery] int? stationId = null, [FromQuery] int? dishId = null,
        [FromQuery] string? shift = null, [FromQuery] bool unassignedOnly = false,
        CancellationToken ct = default)
    {
        // Session middleware validates and replaces these claims. Also verify the
        // exact active membership so another restaurant or role cannot be used.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (User.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(userId) ||
            !int.TryParse(User.FindFirstValue(StaffSessionClaims.RestaurantId), out var restaurantId) ||
            restaurantId <= 0 ||
            !int.TryParse(User.FindFirstValue(StaffSessionClaims.MembershipId), out var membershipId) ||
            membershipId <= 0)
            return Unauthorized();

        if (!User.IsInRole(StaffRoleNames.Administrator) ||
            !await db.StaffMemberships.AsNoTracking().AnyAsync(m =>
                m.Id == membershipId && m.RestaurantId == restaurantId && m.UserId == userId &&
                m.Role == StaffRoleNames.Administrator && m.Status == MembershipStatus.Active, ct))
            return Forbid();

        if (!fromDate.HasValue || !throughDate.HasValue || fromDate.Value == DateOnly.MinValue ||
            throughDate.Value < fromDate.Value || throughDate.Value == DateOnly.MaxValue)
            return BadRequest(new { error = "Provide an ordered fromDate and throughDate (yyyy-MM-dd) with valid date boundaries." });
        if (stationId is <= 0 || dishId is <= 0 || (unassignedOnly && stationId.HasValue))
            return BadRequest(new { error = "Use positive filter IDs; stationId and unassignedOnly cannot be combined." });
        if (shift is not null && shift is not (PreparationAnalyticsQuery.Day or
            PreparationAnalyticsQuery.Evening or PreparationAnalyticsQuery.Night))
            return BadRequest(new { error = "shift must be Day, Evening or Night." });

        var restaurant = await db.Restaurants.AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == restaurantId, ct);
        if (restaurant is null) return NotFound();
        if (string.IsNullOrWhiteSpace(restaurant.TimeZoneId))
            return Conflict(new { error = "Configure the restaurant time zone before reporting." });

        TimeZoneInfo zone;
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById(restaurant.TimeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return Conflict(new { error = "The restaurant has an invalid time zone configuration." });
        }
        catch (InvalidTimeZoneException)
        {
            return Conflict(new { error = "The restaurant has an invalid time zone configuration." });
        }

        return Ok(await db.ReadPreparationAnalyticsAsync(restaurantId,
            fromDate.Value, throughDate.Value, zone, stationId, dishId, shift, unassignedOnly, ct));
    }
}
