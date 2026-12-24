using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Models;

namespace Restaurant.Api.Data;

// Read models, not stored entities. Gross dish sales are not net cash revenue.
public sealed record DishSales(int DishId, string DishName, string CurrencyCode,
    long UnitsSold, decimal GrossSales);

public sealed record SalesPeriodReport(DateOnly FromDate, DateOnly ThroughDate,
    string TimeZoneId, DateTime StartUtc, DateTime EndUtc,
    IReadOnlyList<DailyRevenue> RevenueByCurrency,
    IReadOnlyList<DailyRevenue> CompletedRevenueByCurrency,
    IReadOnlyList<DishSales> Dishes);

public static class SalesReportingQuery
{
    // The existing billing workflow sets Closed and PaidAtUtc only on full payment.
    // Verify that the bill also has sufficient recorded gross payments by settlement.
    // Refunds are separate cash events; no per-dish refund allocation exists.
    internal static IQueryable<Bill> SettledBills(RestaurantDbContext db, int restaurantId,
        DateTime endUtc) => db.Bills.AsNoTracking().Where(b =>
            b.RestaurantId == restaurantId && b.Order.RestaurantId == restaurantId &&
            b.Order.Status == RestaurantOrderStates.Closed && b.Order.PaidAtUtc.HasValue &&
            b.Order.PaidAtUtc.Value < endUtc && b.TotalAmount > 0m &&
            (b.Payments.Where(p => p.Kind == PaymentRecordKinds.Payment &&
                p.RecordedAtUtc <= b.Order.PaidAtUtc.Value)
                .Sum(p => (decimal?)p.Amount) ?? 0m) >= b.TotalAmount);

    public static IQueryable<DishSales> DishSalesQuery(this RestaurantDbContext db,
        int restaurantId, DateTime startUtc, DateTime endUtc)
    {
        DailyReportingQuery.Validate(restaurantId, startUtc, endUtc);
        var bills = SettledBills(db, restaurantId, endUtc)
            .Where(b => b.Order.PaidAtUtc!.Value >= startUtc);
        // Join one bill per order, never join payment rows to dish rows.
        return from bill in bills
               join item in db.OrderItems.AsNoTracking() on bill.OrderId equals item.OrderId
               where item.KitchenSubmissionId != null && item.PreparationStatus == DishPreparationStates.Ready &&
                     item.ServiceStatus == DishServiceStates.Served && item.Quantity > 0 && item.UnitPriceSnapshot > 0m
               group item by new { item.DishId, bill.CurrencyCode } into g
               select new DishSales(g.Key.DishId, g.Min(i => i.DishNameSnapshot)!,
                   g.Key.CurrencyCode, g.Sum(i => (long)i.Quantity),
                   g.Sum(i => i.Quantity * i.UnitPriceSnapshot));
    }

    public static IQueryable<DailyRevenue> CompletedSalesRevenueQuery(this RestaurantDbContext db,
        int restaurantId, DateTime startUtc, DateTime endUtc)
    {
        var entries = DailyReportingQuery.PaymentEntries(db, restaurantId, startUtc, endUtc);
        var settledIds = SettledBills(db, restaurantId, endUtc).Select(b => b.Id);
        return DailyReportingQuery.AggregateRevenue(entries.Where(p => settledIds.Contains(p.BillId)));
    }

    // Inclusive local date range; UTC interval is half-open, including DST changes.
    public static async Task<SalesPeriodReport> ReadSalesReportAsync(this RestaurantDbContext db,
        int restaurantId, DateOnly fromDate, DateOnly throughDate, CancellationToken ct = default)
    {
        if (restaurantId <= 0) throw new ArgumentOutOfRangeException(nameof(restaurantId));
        if (throughDate < fromDate || throughDate == DateOnly.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(throughDate));
        var restaurant = await db.Restaurants.AsNoTracking().SingleOrDefaultAsync(r => r.Id == restaurantId, ct)
            ?? throw new InvalidOperationException("Restaurant not found.");
        if (string.IsNullOrWhiteSpace(restaurant.TimeZoneId))
            throw new InvalidOperationException("Configure the restaurant time zone before reporting.");
        var zone = TimeZoneInfo.FindSystemTimeZoneById(restaurant.TimeZoneId);
        var (start, _) = DailyReportingQuery.GetUtcBounds(fromDate, zone);
        var (_, end) = DailyReportingQuery.GetUtcBounds(throughDate, zone);
        var revenue = await db.DailyRevenueQuery(restaurantId, start, end).ToListAsync(ct);
        var completed = await db.CompletedSalesRevenueQuery(restaurantId, start, end).ToListAsync(ct);
        var dishes = await db.DishSalesQuery(restaurantId, start, end).ToListAsync(ct);
        return new SalesPeriodReport(fromDate, throughDate, zone.Id, start, end,
            revenue.OrderBy(r => r.CurrencyCode, StringComparer.Ordinal).ToArray(),
            completed.OrderBy(r => r.CurrencyCode, StringComparer.Ordinal).ToArray(),
            dishes.OrderByDescending(d => d.UnitsSold).ThenBy(d => d.DishId)
                .ThenBy(d => d.CurrencyCode, StringComparer.Ordinal).ToArray());
    }
}
