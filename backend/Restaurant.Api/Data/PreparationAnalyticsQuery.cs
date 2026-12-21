using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Dtos.Reports;
using Restaurant.Api.Models;
using Restaurant.Api.Services.Orders;

namespace Restaurant.Api.Data;

/// <summary>Restaurant-local, preparation-start based analytics for submitted dish lines.</summary>
public static class PreparationAnalyticsQuery
{
    // Match the existing preparation-time UI shift definitions, but use restaurant time.
    public const string Day = "Day";
    public const string Evening = "Evening";
    public const string Night = "Night";

    public static string ShiftFor(DateTime timestampUtc, TimeZoneInfo zone)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(timestampUtc, zone);
        return local.Hour is >= 6 and < 14 ? Day :
               local.Hour is >= 14 and < 22 ? Evening : Night;
    }

    public static async Task<PreparationAnalyticsResponse> ReadPreparationAnalyticsAsync(
        this RestaurantDbContext db, int restaurantId, DateOnly fromDate,
        DateOnly throughDate, TimeZoneInfo zone,
        int? stationId = null, int? dishId = null, string? shift = null,
        bool unassignedOnly = false, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(zone);
        if (fromDate == DateOnly.MinValue || throughDate < fromDate ||
            throughDate == DateOnly.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(throughDate));
        if (stationId is <= 0 || dishId is <= 0 || (unassignedOnly && stationId.HasValue))
            throw new ArgumentException("Invalid station or dish filter.");
        if (shift is not null && shift is not (Day or Evening or Night))
            throw new ArgumentException("Invalid shift.", nameof(shift));

        var (startUtc, _) = DailyReportingQuery.GetUtcBounds(fromDate, zone);
        var (_, endUtc) = DailyReportingQuery.GetUtcBounds(throughDate, zone);
        DailyReportingQuery.Validate(restaurantId, startUtc, endUtc);

        // Restrict restaurant and range in SQL before materializing any rows.
        // Fall back to CreatedAtUtc only for record counts when start is missing.
        // The calculator never uses that fallback to invent a duration.
        var items = db.OrderItems.AsNoTracking().Where(i =>
            i.Order.RestaurantId == restaurantId &&
            i.Order.Status != RestaurantOrderStates.Cancelled &&
            i.KitchenSubmissionId != null &&
            (i.PreparationStartedAtUtc ?? i.CreatedAtUtc) >= startUtc &&
            (i.PreparationStartedAtUtc ?? i.CreatedAtUtc) < endUtc);
        if (dishId.HasValue)
            items = items.Where(i => i.DishId == dishId.Value);

        // US-24 stores one current mapping per (restaurant, dish). The shared
        // menu is global, so never join by DishId alone across restaurants.
        var query =
            from item in items
            join assignment in db.DishKitchenStationAssignments.AsNoTracking()
                .Where(a => a.RestaurantId == restaurantId)
                on item.DishId equals assignment.DishId into assignments
            from assignment in assignments.DefaultIfEmpty()
            select new
            {
                item.Id,
                item.DishId,
                item.DishNameSnapshot,
                item.PreparationStatus,
                item.PreparationStartedAtUtc,
                item.ReadyAtUtc,
                ReferenceUtc = item.PreparationStartedAtUtc ?? item.CreatedAtUtc,
                StationId = assignment == null ? (int?)null : assignment.KitchenStationId,
                StationName = assignment == null ? "Unassigned" : assignment.KitchenStation.Name
            };

        if (stationId.HasValue)
            query = query.Where(r => r.StationId == stationId.Value);
        if (unassignedOnly)
            query = query.Where(r => !r.StationId.HasValue);

        // Use the existing calculator and platform time-zone conversion, which
        // also handle DST. Materialize only the narrow, already filtered projection.
        var source = await query.ToListAsync(ct);
        var records = source.Select(r => new AnalyticsRecord(
            r.Id, r.DishId, r.DishNameSnapshot, r.StationId, r.StationName,
            r.ReferenceUtc, ShiftFor(r.ReferenceUtc, zone),
            DishPreparationTimeCalculator.Calculate(r.PreparationStatus,
                r.PreparationStartedAtUtc, r.ReadyAtUtc)))
            .Where(r => shift is null || r.Shift == shift)
            .ToArray();

        var byStation = records.GroupBy(r => r.StationId)
            .OrderBy(g => g.Key.HasValue ? 0 : 1).ThenBy(g => g.Key)
            .Select(g => new PreparationStationAnalytics(g.Key, g.First().StationName, Summarize(g)))
            .ToArray();
        // Keep stable dish IDs across menu renames; display the most recent snapshot.
        var byDish = records.GroupBy(r => r.DishId).OrderBy(g => g.Key)
            .Select(g => new PreparationDishAnalytics(g.Key,
                g.OrderByDescending(r => r.ReferenceUtc).ThenByDescending(r => r.Id).First().DishName,
                Summarize(g))).ToArray();
        var byShift = records.GroupBy(r => r.Shift)
            .OrderBy(g => g.Key == Day ? 0 : g.Key == Evening ? 1 : 2)
            .Select(g => new PreparationShiftAnalytics(g.Key, Summarize(g))).ToArray();

        return new PreparationAnalyticsResponse(restaurantId, fromDate, throughDate, zone.Id,
            startUtc, endUtc, Summarize(records), byStation, byDish, byShift);
    }

    private static PreparationAnalyticsMetrics Summarize(IEnumerable<AnalyticsRecord> records)
    {
        int count = 0, samples = 0, inProgress = 0, notStarted = 0, invalid = 0;
        double total = 0;
        foreach (var record in records)
        {
            count++;
            var measurement = record.Measurement;
            switch (measurement.Status)
            {
                case "Completed" when measurement.DurationSeconds is double seconds:
                    samples++;
                    total += seconds;
                    break;
                case "InProgress":
                    inProgress++;
                    break;
                case "NotStarted":
                    notStarted++;
                    break;
                default:
                    invalid++;
                    break;
            }
        }
        return new PreparationAnalyticsMetrics(count, samples, inProgress, notStarted,
            invalid, total, samples == 0 ? null : total / samples);
    }

    private sealed record AnalyticsRecord(int Id, int DishId, string DishName,
        int? StationId, string StationName, DateTime ReferenceUtc, string Shift,
        DishPreparationMeasurement Measurement);
}
