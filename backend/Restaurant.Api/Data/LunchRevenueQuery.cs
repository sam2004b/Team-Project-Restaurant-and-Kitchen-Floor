using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Models;

namespace Restaurant.Api.Data;

public sealed record LunchRevenueByCurrency(
    string CurrencyCode,
    decimal LunchRevenue, decimal NonLunchRevenue, decimal UnclassifiedRevenue,
    decimal TotalRevenue,
    decimal LunchGrossSales, decimal NonLunchGrossSales, decimal UnclassifiedGrossSales);

public sealed record LunchRevenueReport(
    DateOnly FromDate, DateOnly ThroughDate, string TimeZoneId,
    IReadOnlyList<LunchRevenueByCurrency> RevenueByCurrency);

public static class LunchRevenueQuery
{
    private sealed record BillCash(int BillId, string CurrencyCode, decimal SignedAmount, long Count);
    private sealed record BillWeight(int BillId, string CurrencyCode,
        DateTime PaidAtUtc, bool? IsLunch, decimal Gross);

    public static async Task<LunchRevenueReport> ReadLunchRevenueAsync(
        this RestaurantDbContext db, int restaurantId,
        DateOnly fromDate, DateOnly throughDate, TimeZoneInfo zone,
        CancellationToken ct = default)
    {
        if (throughDate < fromDate || throughDate == DateOnly.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(throughDate));
        var (start, _) = DailyReportingQuery.GetUtcBounds(fromDate, zone);
        var (_, end) = DailyReportingQuery.GetUtcBounds(throughDate, zone);
        DailyReportingQuery.Validate(restaurantId, start, end);

        // Same completed-sales cohort as US-22. Cancelled/unpaid orders do not
        // contribute, and refunds count on their own recorded local date.
        var settled = SalesReportingQuery.SettledBills(db, restaurantId, end);
        var settledIds = settled.Select(b => b.Id);
        var entries = DailyReportingQuery.PaymentEntries(db, restaurantId, start, end)
            .Where(p => settledIds.Contains(p.BillId));

        // Group identical events, not net amounts: rounding per event makes
        // splitting a report into adjacent date ranges additive.
        var cash = await entries.GroupBy(p => new { p.BillId, p.Bill.CurrencyCode, p.Kind, p.Amount })
            .Select(g => new BillCash(g.Key.BillId, g.Key.CurrencyCode,
                g.Key.Kind == PaymentRecordKinds.Payment ? g.Key.Amount : -g.Key.Amount,
                g.LongCount()))
            .ToListAsync(ct);

        // Group eligible lines separately from financial events to avoid
        // double counting when a bill has several items and split payments.
        var relevantBills = settled.Where(b => b.Order.PaidAtUtc!.Value >= start ||
            entries.Any(p => p.BillId == b.Id));
        var weights = await (
            from bill in relevantBills
            join item in db.OrderItems.AsNoTracking() on bill.OrderId equals item.OrderId
            where item.KitchenSubmissionId != null &&
                item.PreparationStatus == DishPreparationStates.Ready &&
                item.ServiceStatus == DishServiceStates.Served &&
                item.Quantity > 0 && item.UnitPriceSnapshot > 0m
            group item by new
            {
                BillId = bill.Id, bill.CurrencyCode,
                PaidAtUtc = bill.Order.PaidAtUtc!.Value, item.IsLunchPriceSnapshot
            } into g
            select new BillWeight(g.Key.BillId, g.Key.CurrencyCode, g.Key.PaidAtUtc,
                g.Key.IsLunchPriceSnapshot, g.Sum(i => i.Quantity * i.UnitPriceSnapshot))
            ).ToListAsync(ct);

        var weightsByBill = weights.ToLookup(w => w.BillId);
        var totals = new Dictionary<string, Totals>(StringComparer.Ordinal);
        Totals ForCurrency(string currency)
        {
            if (!totals.TryGetValue(currency, out var total))
                totals.Add(currency, total = new Totals());
            return total;
        }

        // Gross dish sales are recognized at settlement, consistent with the
        // existing best-selling dish report; they intentionally exclude refunds.
        foreach (var weight in weights.Where(w => w.PaidAtUtc >= start))
        {
            var total = ForCurrency(weight.CurrencyCode);
            if (weight.IsLunch == true) total.LunchGross += weight.Gross;
            else if (weight.IsLunch == false) total.RegularGross += weight.Gross;
            else total.UnknownGross += weight.Gross;
        }

        // There is no per-item payment/refund allocation. Use proportional
        // recorded line values, including unknown historical pricing modes.
        // Round cumulative allocations to cents and reconcile the residual.
        foreach (var payment in cash)
        {
            var total = ForCurrency(payment.CurrencyCode);
            var billWeights = weightsByBill[payment.BillId];
            var lunch = billWeights.Where(w => w.IsLunch == true).Sum(w => w.Gross);
            var regular = billWeights.Where(w => w.IsLunch == false).Sum(w => w.Gross);
            var gross = billWeights.Sum(w => w.Gross);
            if (gross <= 0m)
            {
                total.Unknown += payment.SignedAmount * payment.Count;
                continue;
            }

            var lunchCash = decimal.Round(payment.SignedAmount * (lunch / gross), 2,
                MidpointRounding.AwayFromZero);
            var knownCash = decimal.Round(payment.SignedAmount * ((lunch + regular) / gross), 2,
                MidpointRounding.AwayFromZero);
            total.Lunch += lunchCash * payment.Count;
            total.Regular += (knownCash - lunchCash) * payment.Count;
            total.Unknown += (payment.SignedAmount - knownCash) * payment.Count;
        }

        return new LunchRevenueReport(fromDate, throughDate, zone.Id,
            totals.OrderBy(t => t.Key, StringComparer.Ordinal)
                .Select(t => new LunchRevenueByCurrency(t.Key,
                    t.Value.Lunch, t.Value.Regular, t.Value.Unknown,
                    t.Value.Lunch + t.Value.Regular + t.Value.Unknown,
                    t.Value.LunchGross, t.Value.RegularGross, t.Value.UnknownGross))
                .ToArray());
    }

    private sealed class Totals
    {
        public decimal Lunch, Regular, Unknown;
        public decimal LunchGross, RegularGross, UnknownGross;
    }
}
