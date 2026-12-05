using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Models;

namespace Restaurant.Api.Data;

// Read models only; not mapped entities or HTTP contracts.
public sealed record DailyRevenue(string CurrencyCode, decimal Revenue);
public sealed record DailyRestaurantReport(DateOnly LocalDate, string TimeZoneId,
    DateTime StartUtc, DateTime EndUtc, int OrderCount, IReadOnlyList<DailyRevenue> RevenueByCurrency);

public static class DailyReportingQuery
{
    public static (DateTime StartUtc, DateTime EndUtc) GetUtcBounds(DateOnly date, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        return (Boundary(date, zone), Boundary(date.AddDays(1), zone));
    }

    private static DateTime Boundary(DateOnly date, TimeZoneInfo zone)
    {
        var local = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        // A midnight inside a clock-forward gap starts at the first valid minute.
        // Handles skipped dates as well as ordinary DST transitions.
        while (zone.IsInvalidTime(local))
            local = local.AddMinutes(1);
        // At repeated midnight use its earliest UTC occurrence.
        if (zone.IsAmbiguousTime(local))
            return new DateTimeOffset(local, zone.GetAmbiguousTimeOffsets(local).Max()).UtcDateTime;
        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }

    public static IQueryable<DailyRevenue> DailyRevenueQuery(this RestaurantDbContext db,
        int restaurantId, DateTime startUtc, DateTime endUtc)
    {
        return AggregateRevenue(PaymentEntries(db, restaurantId, startUtc, endUtc));
    }

    internal static IQueryable<PaymentRecord> PaymentEntries(RestaurantDbContext db,
        int restaurantId, DateTime startUtc, DateTime endUtc)
    {
        Validate(restaurantId, startUtc, endUtc);
        return db.PaymentRecords.AsNoTracking()
            .Where(p => p.RestaurantId == restaurantId && p.RecordedAtUtc >= startUtc && p.RecordedAtUtc < endUtc)
            .Where(p => p.Kind == PaymentRecordKinds.Payment || p.Kind == PaymentRecordKinds.Refund);
    }

    internal static IQueryable<DailyRevenue> AggregateRevenue(IQueryable<PaymentRecord> entries) =>
        entries.GroupBy(p => p.Bill.CurrencyCode)
            .Select(g => new DailyRevenue(g.Key,
                g.Sum(p => p.Kind == PaymentRecordKinds.Payment ? p.Amount : -p.Amount)));

    public static IQueryable<RestaurantOrder> DailyOrdersQuery(this RestaurantDbContext db,
        int restaurantId, DateTime startUtc, DateTime endUtc)
    {
        Validate(restaurantId, startUtc, endUtc);
        return db.Orders.AsNoTracking().Where(o => o.RestaurantId == restaurantId &&
            o.CreatedAtUtc >= startUtc && o.CreatedAtUtc < endUtc);
    }

    public static async Task<DailyRestaurantReport> ReadDailyReportAsync(this RestaurantDbContext db,
        int restaurantId, DateOnly localDate, CancellationToken ct = default)
    {
        if (restaurantId <= 0) throw new ArgumentOutOfRangeException(nameof(restaurantId));
        var restaurant = await db.Restaurants.AsNoTracking().SingleOrDefaultAsync(r => r.Id == restaurantId, ct)
            ?? throw new InvalidOperationException("Restaurant not found.");
        if (string.IsNullOrWhiteSpace(restaurant.TimeZoneId))
            throw new InvalidOperationException("Configure the restaurant time zone before reporting.");
        var zone = TimeZoneInfo.FindSystemTimeZoneById(restaurant.TimeZoneId);
        var (start, end) = GetUtcBounds(localDate, zone);
        var count = await db.DailyOrdersQuery(restaurantId, start, end).CountAsync(ct);
        var revenue = await db.DailyRevenueQuery(restaurantId, start, end).ToListAsync(ct);
        return new DailyRestaurantReport(localDate, zone.Id, start, end, count,
            revenue.OrderBy(r => r.CurrencyCode, StringComparer.Ordinal).ToArray());
    }

    internal static void Validate(int restaurantId, DateTime startUtc, DateTime endUtc)
    {
        if (restaurantId <= 0) throw new ArgumentOutOfRangeException(nameof(restaurantId));
        if (startUtc.Kind != DateTimeKind.Utc || endUtc.Kind != DateTimeKind.Utc || endUtc < startUtc)
            throw new ArgumentException("An ordered UTC interval is required.");
    }
}
