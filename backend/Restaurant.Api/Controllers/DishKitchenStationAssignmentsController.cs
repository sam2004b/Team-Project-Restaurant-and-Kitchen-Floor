using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Data;
using Restaurant.Api.Dtos.Settings;
using Restaurant.Api.Models;
using Restaurant.Api.Services.Administration;

namespace Restaurant.Api.Controllers;

/// <summary>Assigns a shared menu dish to a station within one restaurant.</summary>
[ApiController]
[Authorize(Roles = StaffRoleNames.Administrator)]
[Route("restaurants/{restaurantId:int}/dishes/{dishId:int}/station")]
public sealed class DishKitchenStationAssignmentsController : ControllerBase
{
    private readonly RestaurantDbContext _db;
    private readonly RestaurantAccessService _access;

    public DishKitchenStationAssignmentsController(
        RestaurantDbContext db,
        RestaurantAccessService access)
    {
        _db = db;
        _access = access;
    }

    [HttpGet]
    public async Task<IActionResult> Get(int restaurantId, int dishId, CancellationToken ct)
    {
        if (!await _access.IsActiveAdminAsync(User, restaurantId, ct))
            return Forbid();

        if (!await _db.Dishes.AnyAsync(d => d.Id == dishId, ct))
            return NotFound(new { error = "Dish not found." });

        var assignment = await _db.DishKitchenStationAssignments
            .AsNoTracking()
            .Where(a => a.RestaurantId == restaurantId && a.DishId == dishId)
            .Select(a => new DishKitchenStationAssignmentView(
                a.RestaurantId, a.DishId, a.KitchenStationId, a.KitchenStation.Name))
            .SingleOrDefaultAsync(ct);

        return assignment is null
            ? NotFound(new { error = "Dish has no kitchen station assigned." })
            : Ok(assignment);
    }

    [HttpPut]
    public async Task<IActionResult> Assign(
        int restaurantId,
        int dishId,
        [FromBody] AssignDishKitchenStationRequest request,
        CancellationToken ct)
    {
        if (!await _access.IsActiveAdminAsync(User, restaurantId, ct))
            return Forbid();
        if (dishId <= 0 || request.KitchenStationId <= 0)
            return BadRequest(new { error = "Dish and station IDs must be positive." });
        if (!await _db.Dishes.AnyAsync(d => d.Id == dishId, ct))
            return NotFound(new { error = "Dish not found." });

        var station = await _db.KitchenStations.SingleOrDefaultAsync(
            s => s.RestaurantId == restaurantId && s.Id == request.KitchenStationId,
            ct);
        if (station is null)
            return NotFound(new { error = "Station does not belong to this restaurant." });
        if (!station.IsActive)
            return Conflict(new { error = "An inactive station cannot be assigned to a dish." });

        var assignment = await _db.DishKitchenStationAssignments.SingleOrDefaultAsync(
            a => a.RestaurantId == restaurantId && a.DishId == dishId, ct);
        if (assignment is null)
        {
            assignment = new DishKitchenStationAssignment
            {
                RestaurantId = restaurantId,
                DishId = dishId,
                KitchenStationId = station.Id
            };
            _db.DishKitchenStationAssignments.Add(assignment);
        }
        else
        {
            assignment.KitchenStationId = station.Id;
        }

        await _db.SaveChangesAsync(ct);
        return Ok(new DishKitchenStationAssignmentView(
            restaurantId, dishId, station.Id, station.Name));
    }
}
