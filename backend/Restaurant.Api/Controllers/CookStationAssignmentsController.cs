using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Data;
using Restaurant.Api.Dtos.Settings;
using Restaurant.Api.Models;
using Restaurant.Api.Services.Administration;
using Restaurant.Api.Services.Orders;

namespace Restaurant.Api.Controllers;

[ApiController]
[Authorize(Roles = StaffRoleNames.Administrator)]
[Route("restaurants/{restaurantId:int}/staff/{membershipId:int}/station")]
public sealed class CookStationAssignmentsController : ControllerBase
{
    private readonly RestaurantDbContext _db;
    private readonly RestaurantAccessService _access;
    private readonly IKitchenUpdateNotifier _updates;

    public CookStationAssignmentsController(RestaurantDbContext db,
        RestaurantAccessService access, IKitchenUpdateNotifier updates)
    {
        _db = db;
        _access = access;
        _updates = updates;
    }

    [HttpGet]
    public async Task<IActionResult> Get(int restaurantId, int membershipId, CancellationToken ct)
    {
        if (!await _access.IsActiveAdminAsync(User, restaurantId, ct))
            return Forbid();
        var assignment = await _db.CookStationAssignments.AsNoTracking()
            .Where(a => a.RestaurantId == restaurantId && a.StaffMembershipId == membershipId)
            .Select(a => new CookStationView(a.RestaurantId, a.StaffMembershipId,
                a.KitchenStationId, a.KitchenStation.Name, a.KitchenStation.IsActive))
            .SingleOrDefaultAsync(ct);
        return assignment is null ? NotFound() : Ok(assignment);
    }

    [HttpPut]
    public async Task<IActionResult> Assign(int restaurantId, int membershipId,
        [FromBody] AssignCookStationRequest request, CancellationToken ct)
    {
        if (!await _access.IsActiveAdminAsync(User, restaurantId, ct))
            return Forbid();
        if (membershipId <= 0 || request.KitchenStationId <= 0)
            return BadRequest(new { error = "Membership and station IDs must be positive." });

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        if (!await _access.LockRestaurantAsync(restaurantId, ct))
            return NotFound();
        if (!await _access.IsActiveAdminAsync(User, restaurantId, ct))
            return Forbid();

        var member = await _db.StaffMemberships.AsNoTracking().SingleOrDefaultAsync(
            m => m.RestaurantId == restaurantId && m.Id == membershipId, ct);
        if (member is null) return NotFound();
        if (member.Role != StaffRoleNames.Chef || member.Status != MembershipStatus.Active)
            return Conflict(new { error = "Only active chefs may be assigned a station." });

        var station = await _db.KitchenStations.AsNoTracking().SingleOrDefaultAsync(
            s => s.RestaurantId == restaurantId && s.Id == request.KitchenStationId, ct);
        if (station is null) return NotFound();
        if (!station.IsActive)
            return Conflict(new { error = "Cannot assign an inactive station." });

        var assignment = await _db.CookStationAssignments.SingleOrDefaultAsync(
            a => a.RestaurantId == restaurantId && a.StaffMembershipId == membershipId, ct);
        if (assignment is null)
        {
            assignment = new CookStationAssignment
            {
                RestaurantId = restaurantId, StaffMembershipId = membershipId,
                KitchenStationId = station.Id
            };
            _db.CookStationAssignments.Add(assignment);
        }
        else
            assignment.KitchenStationId = station.Id;

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await _updates.NotifyKitchenChangedAsync(ct);
        return Ok(new CookStationView(restaurantId, membershipId, station.Id, station.Name, station.IsActive));
    }

    [HttpDelete]
    public async Task<IActionResult> Unassign(int restaurantId, int membershipId, CancellationToken ct)
    {
        if (!await _access.IsActiveAdminAsync(User, restaurantId, ct))
            return Forbid();
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        if (!await _access.LockRestaurantAsync(restaurantId, ct))
            return NotFound();
        if (!await _access.IsActiveAdminAsync(User, restaurantId, ct))
            return Forbid();
        if (!await _db.StaffMemberships.AnyAsync(
            m => m.RestaurantId == restaurantId && m.Id == membershipId, ct))
            return NotFound();

        var assignment = await _db.CookStationAssignments.SingleOrDefaultAsync(
            a => a.RestaurantId == restaurantId && a.StaffMembershipId == membershipId, ct);
        if (assignment is not null)
        {
            _db.CookStationAssignments.Remove(assignment);
            await _db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        await _updates.NotifyKitchenChangedAsync(ct);
        return NoContent();
    }
}
