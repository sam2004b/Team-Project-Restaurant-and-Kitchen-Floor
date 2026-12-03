using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Restaurant.Api.Data;
using Restaurant.Api.Models;
using Restaurant.Api.Security;

namespace Restaurant.Api.Controllers;

public sealed record CreateReservationRequest(
    int DiningTableId,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    int PartySize);

public sealed record UpdateReservationRequest(
    int DiningTableId,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    int PartySize);

/// <summary>Reception manager reservation and table-availability endpoints.</summary>
[ApiController]
[Authorize(Roles = StaffRoleNames.ReceptionManager + "," + StaffRoleNames.Administrator)]
[Route("")]
public sealed class ReceptionReservationsController(RestaurantDbContext db) : ControllerBase
{
    [HttpGet("tables/available")]
    public async Task<IActionResult> GetAvailableTables(
        [FromQuery] DateTimeOffset startsAt,
        [FromQuery] DateTimeOffset endsAt,
        [FromQuery] int partySize,
        CancellationToken ct)
    {
        if (!TryGetRestaurantId(out var restaurantId)) return Unauthorized();
        if (!await HasActiveMembership(restaurantId, ct)) return Forbid();
        if (!ValidPeriod(startsAt, endsAt) || partySize <= 0)
            return BadRequest(new { error = "Valid start/end times and a positive partySize are required." });

        var tables = await db.AvailableTables(restaurantId, startsAt.UtcDateTime,
                endsAt.UtcDateTime, partySize)
            .Select(t => new { t.Id, t.TableNumber, t.SeatCount })
            .ToListAsync(ct);
        return Ok(tables);
    }

    [HttpGet("reservations")]
    public async Task<IActionResult> GetReservations(CancellationToken ct)
    {
        if (!TryGetRestaurantId(out var restaurantId)) return Unauthorized();
        if (!await HasActiveMembership(restaurantId, ct)) return Forbid();

        var reservations = await db.Reservations.AsNoTracking()
            .Where(r => r.RestaurantId == restaurantId)
            .OrderBy(r => r.StartsAtUtc)
            .Select(r => new
            {
                r.Id, r.DiningTableId, TableNumber = r.DiningTable.TableNumber,
                r.StartsAtUtc, r.EndsAtUtc, r.PartySize, r.Status
            }).ToListAsync(ct);
        return Ok(reservations);
    }

    [HttpPost("reservations")]
    public async Task<IActionResult> CreateReservation(
        [FromBody] CreateReservationRequest request, CancellationToken ct)
    {
        if (!TryGetRestaurantId(out var restaurantId)) return Unauthorized();
        if (!await HasActiveMembership(restaurantId, ct)) return Forbid();
        if (!ValidRequest(request.DiningTableId, request.StartsAt, request.EndsAt, request.PartySize))
            return BadRequest(new { error = "A valid table, period and positive partySize are required." });

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await LockRestaurant(restaurantId, ct)) return NotFound();
        var validation = await ValidateTableAndAvailability(restaurantId, request.DiningTableId,
            request.StartsAt, request.EndsAt, request.PartySize, null, ct);
        if (validation is not null) return validation;

        var reservation = new Reservation
        {
            RestaurantId = restaurantId,
            DiningTableId = request.DiningTableId,
            StartsAtUtc = request.StartsAt.UtcDateTime,
            EndsAtUtc = request.EndsAt.UtcDateTime,
            PartySize = request.PartySize,
            Status = ReservationStates.Confirmed
        };
        db.Reservations.Add(reservation);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (IsReservationOverlap(ex))
        { return Conflict(new { error = "The table is already reserved for that time." }); }
        await tx.CommitAsync(ct);
        return CreatedAtAction(nameof(GetReservations), null, new
        {
            reservation.Id, reservation.DiningTableId, reservation.StartsAtUtc,
            reservation.EndsAtUtc, reservation.PartySize, reservation.Status
        });
    }

    [HttpPut("reservations/{reservationId:int}")]
    public async Task<IActionResult> UpdateReservation(
        int reservationId, [FromBody] UpdateReservationRequest request, CancellationToken ct)
    {
        if (reservationId <= 0) return BadRequest(new { error = "Invalid reservation ID." });
        if (!TryGetRestaurantId(out var restaurantId)) return Unauthorized();
        if (!await HasActiveMembership(restaurantId, ct)) return Forbid();
        if (!ValidRequest(request.DiningTableId, request.StartsAt, request.EndsAt, request.PartySize))
            return BadRequest(new { error = "A valid table, period and positive partySize are required." });

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await LockRestaurant(restaurantId, ct)) return NotFound();
        var reservation = await db.Reservations.SingleOrDefaultAsync(
            r => r.Id == reservationId && r.RestaurantId == restaurantId, ct);
        if (reservation is null) return NotFound();
        if (reservation.Status != ReservationStates.Confirmed)
            return Conflict(new { error = "Only confirmed reservations can be moved or edited." });

        var validation = await ValidateTableAndAvailability(restaurantId, request.DiningTableId,
            request.StartsAt, request.EndsAt, request.PartySize, reservationId, ct);
        if (validation is not null) return validation;

        reservation.DiningTableId = request.DiningTableId;
        reservation.StartsAtUtc = request.StartsAt.UtcDateTime;
        reservation.EndsAtUtc = request.EndsAt.UtcDateTime;
        reservation.PartySize = request.PartySize;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (IsReservationOverlap(ex))
        { return Conflict(new { error = "The table is already reserved for that time." }); }
        await tx.CommitAsync(ct);
        return Ok(new { reservation.Id, reservation.DiningTableId, reservation.StartsAtUtc,
            reservation.EndsAtUtc, reservation.PartySize, reservation.Status });
    }

    [HttpPost("reservations/{reservationId:int}/cancel")]
    public async Task<IActionResult> CancelReservation(int reservationId, CancellationToken ct)
    {
        if (reservationId <= 0) return BadRequest(new { error = "Invalid reservation ID." });
        if (!TryGetRestaurantId(out var restaurantId)) return Unauthorized();
        if (!await HasActiveMembership(restaurantId, ct)) return Forbid();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await LockRestaurant(restaurantId, ct)) return NotFound();
        var reservation = await db.Reservations.SingleOrDefaultAsync(
            r => r.Id == reservationId && r.RestaurantId == restaurantId, ct);
        if (reservation is null) return NotFound();
        if (reservation.Status != ReservationStates.Confirmed)
            return Conflict(new { error = "Only confirmed reservations can be cancelled." });

        reservation.Status = ReservationStates.Cancelled;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(new { reservation.Id, reservation.Status });
    }

    private async Task<IActionResult?> ValidateTableAndAvailability(
        int restaurantId, int tableId, DateTimeOffset startsAt, DateTimeOffset endsAt,
        int partySize, int? excludeReservationId, CancellationToken ct)
    {
        var table = await db.DiningTables.AsNoTracking().SingleOrDefaultAsync(
            t => t.Id == tableId && t.RestaurantId == restaurantId && t.IsActive, ct);
        if (table is null) return BadRequest(new { error = "The selected table is not active in this restaurant." });
        if (partySize > table.SeatCount)
            return BadRequest(new { error = "Party size exceeds the selected table capacity." });

        var start = startsAt.UtcDateTime;
        var end = endsAt.UtcDateTime;
        var overlap = await db.Reservations.AnyAsync(r =>
            r.RestaurantId == restaurantId && r.DiningTableId == tableId &&
            r.Status == ReservationStates.Confirmed && r.Id != excludeReservationId &&
            r.StartsAtUtc < end && start < r.EndsAtUtc, ct);
        if (overlap) return Conflict(new { error = "The table is already reserved for that time." });

        var occupied = await db.Orders.AnyAsync(o => o.RestaurantId == restaurantId &&
            o.DiningTableId == tableId &&
            (o.Status == RestaurantOrderStates.Open || o.Status == RestaurantOrderStates.Sent), ct);
        if (occupied) return Conflict(new { error = "The table currently has an open order." });
        return null;
    }

    private async Task<bool> HasActiveMembership(int restaurantId, CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(StaffSessionClaims.MembershipId), out var membershipId) ||
            membershipId <= 0 || !StaffSessionScope.Matches(User, restaurantId)) return false;
        var role = User.FindFirstValue(StaffSessionClaims.RestaurantRole);
        if (role is not (StaffRoleNames.ReceptionManager or StaffRoleNames.Administrator)) return false;
        return await db.StaffMemberships.AnyAsync(m => m.Id == membershipId &&
            m.RestaurantId == restaurantId && m.Status == MembershipStatus.Active && m.Role == role, ct);
    }

    private bool TryGetRestaurantId(out int restaurantId) =>
        int.TryParse(User.FindFirstValue(StaffSessionClaims.RestaurantId), out restaurantId) && restaurantId > 0;

    private async Task<bool> LockRestaurant(int restaurantId, CancellationToken ct)
    {
        var rows = await db.Restaurants.FromSqlInterpolated(
            $"SELECT * FROM restaurants WHERE \"Id\" = {restaurantId} FOR UPDATE")
            .ToListAsync(ct);
        return rows.Count == 1;
    }

    private static bool ValidPeriod(DateTimeOffset startsAt, DateTimeOffset endsAt) => endsAt > startsAt;
    private static bool ValidRequest(int tableId, DateTimeOffset startsAt, DateTimeOffset endsAt, int partySize) =>
        tableId > 0 && partySize > 0 && ValidPeriod(startsAt, endsAt);

    private static bool IsReservationOverlap(DbUpdateException exception) =>
        exception.InnerException is PostgresException postgres && postgres.SqlState == "23P01";
}
