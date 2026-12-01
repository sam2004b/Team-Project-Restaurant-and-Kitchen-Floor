
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Restaurant.Api.Models;
using Restaurant.Api.Security;
using Restaurant.Api.Services.Orders;

namespace Restaurant.Api.Controllers;

[ApiController]
[Authorize(Roles = StaffRoleNames.Administrator)]
[Route("reports/preparation-times")]
public sealed class PreparationTimeReportsController(
    DishPreparationTimeReportQueryService reports) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] DateTimeOffset? fromUtc = null,
        [FromQuery] DateTimeOffset? toUtc = null,
        CancellationToken ct = default)
    {
        var restaurantClaim = User.FindFirstValue(StaffSessionClaims.RestaurantId);

        if (!int.TryParse(restaurantClaim, out var restaurantId) || restaurantId <= 0)
            return Forbid();

        if (fromUtc.HasValue && toUtc.HasValue && fromUtc.Value > toUtc.Value)
            return BadRequest(new { error = "fromUtc cannot be later than toUtc." });

        var report = await reports.GetAsync(
            restaurantId,
            fromUtc?.UtcDateTime,
            toUtc?.UtcDateTime,
            ct);

        return Ok(report);
    }
}
