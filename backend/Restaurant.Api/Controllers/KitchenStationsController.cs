using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Restaurant.Api.Data;
using Restaurant.Api.Dtos.Settings;
using Restaurant.Api.Models;
using Restaurant.Api.Services.Administration;

namespace Restaurant.Api.Controllers;

/// <summary>Restaurant-scoped administration of configurable kitchen stations.</summary>
[ApiController]
[Authorize(Roles = StaffRoleNames.Administrator)]
[Route("restaurants/{restaurantId:int}/stations")]
public sealed class KitchenStationsController : ControllerBase
{
    private readonly RestaurantDbContext _db;
    private readonly RestaurantAccessService _access;

    public KitchenStationsController(RestaurantDbContext db, RestaurantAccessService access)
    {
        _db = db;
        _access = access;
    }

    [HttpGet]
    public async Task<IActionResult> List(int restaurantId, CancellationToken ct)
    {
        if (!await _access.IsActiveAdminAsync(User, restaurantId, ct))
            return Forbid();

        var stations = await _db.KitchenStations.AsNoTracking()
            .Where(s => s.RestaurantId == restaurantId)
            .OrderBy(s => s.Name).ThenBy(s => s.Id)
            .Select(s => new KitchenStationView(s.Id, s.RestaurantId, s.Name, s.IsActive))
            .ToListAsync(ct);
        return Ok(stations);
    }

    [HttpGet("{stationId:int}")]
    public async Task<IActionResult> Get(int restaurantId, int stationId, CancellationToken ct)
    {
        if (!await _access.IsActiveAdminAsync(User, restaurantId, ct))
            return Forbid();

        var station = await _db.KitchenStations.AsNoTracking()
            .SingleOrDefaultAsync(s => s.RestaurantId == restaurantId && s.Id == stationId, ct);
        return station is null ? NotFound() : Ok(ToView(station));
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        int restaurantId, [FromBody] SaveKitchenStationRequest request, CancellationToken ct)
    {
        if (!await _access.IsActiveAdminAsync(User, restaurantId, ct))
            return Forbid();

        var name = ValidName(request.Name);
        if (name is null)
            return InvalidName();

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        if (!await _access.LockRestaurantAsync(restaurantId, ct))
            return NotFound();
        if (!await _access.IsActiveAdminAsync(User, restaurantId, ct))
            return Forbid();

        var station = new KitchenStation { RestaurantId = restaurantId, Name = name };
        _db.KitchenStations.Add(station);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsDuplicateName(ex))
        {
            return DuplicateName();
        }
        await tx.CommitAsync(ct);
        return CreatedAtAction(nameof(Get), new { restaurantId, stationId = station.Id }, ToView(station));
    }

    [HttpPut("{stationId:int}")]
    public async Task<IActionResult> Rename(
        int restaurantId, int stationId, [FromBody] SaveKitchenStationRequest request, CancellationToken ct)
    {
        if (!await _access.IsActiveAdminAsync(User, restaurantId, ct))
            return Forbid();

        var name = ValidName(request.Name);
        if (name is null)
            return InvalidName();

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        if (!await _access.LockRestaurantAsync(restaurantId, ct))
            return NotFound();
        if (!await _access.IsActiveAdminAsync(User, restaurantId, ct))
            return Forbid();

        var station = await _db.KitchenStations.SingleOrDefaultAsync(
            s => s.RestaurantId == restaurantId && s.Id == stationId, ct);
        if (station is null)
            return NotFound();

        station.Name = name;
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsDuplicateName(ex))
        {
            return DuplicateName();
        }
        await tx.CommitAsync(ct);
        return Ok(ToView(station));
    }

    [HttpPatch("{stationId:int}/deactivate")]
    public async Task<IActionResult> Deactivate(int restaurantId, int stationId, CancellationToken ct)
    {
        if (!await _access.IsActiveAdminAsync(User, restaurantId, ct))
            return Forbid();

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        if (!await _access.LockRestaurantAsync(restaurantId, ct))
            return NotFound();
        if (!await _access.IsActiveAdminAsync(User, restaurantId, ct))
            return Forbid();

        var station = await _db.KitchenStations.SingleOrDefaultAsync(
            s => s.RestaurantId == restaurantId && s.Id == stationId, ct);
        if (station is null)
            return NotFound();

        // Do not remove station IDs referenced by current or historical assignments.
        station.IsActive = false;
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(ToView(station));
    }

    private static string? ValidName(string? value)
    {
        var name = value?.Trim();
        return string.IsNullOrWhiteSpace(name) || name.Length > KitchenStation.MaxNameLength ||
            name.Any(char.IsControl) ? null : name;
    }

    private BadRequestObjectResult InvalidName() =>
        BadRequest(new { error = "Station name must contain 1 to 100 characters and no control characters." });

    private ConflictObjectResult DuplicateName() =>
        Conflict(new { error = "Station name already exists in this restaurant." });

    private static bool IsDuplicateName(DbUpdateException ex) =>
        ex.InnerException is PostgresException pg &&
        pg.SqlState == PostgresErrorCodes.UniqueViolation &&
        pg.ConstraintName == KitchenStation.UniqueNameIndex;

    private static KitchenStationView ToView(KitchenStation station) =>
        new(station.Id, station.RestaurantId, station.Name, station.IsActive);
}
