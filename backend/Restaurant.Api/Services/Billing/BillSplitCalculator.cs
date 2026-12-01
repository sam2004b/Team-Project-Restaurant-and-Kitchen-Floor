using Restaurant.Api.Dtos.Billing;

namespace Restaurant.Api.Services.Billing;

public static class BillSplitCalculator
{
    // Each line is allocated using relative integer weights, e.g. 1:1:1.
    // Allocate the bill's integer cents by largest remainder, breaking ties by ID.
    public static IReadOnlyList<BillShareDto> Calculate(decimal total,
        IReadOnlyList<BillLineDto> lines, IReadOnlyList<BillShareRequest> shares)
    {
        if (total <= 0 || decimal.Round(total, 2) != total || lines.Count == 0 ||
            lines.Any(l => l.LineTotal <= 0) || shares is null || shares.Count is < 2 or > 100 ||
            shares.Any(s => s is null || s.ShareId <= 0 || s.Allocations is null ||
                s.Allocations.Count == 0 || s.Allocations.Any(a => a is null || a.Portions is < 1 or > 1000000) ||
                s.Allocations.Select(a => a.OrderItemId).Distinct().Count() != s.Allocations.Count) ||
            shares.Select(s => s.ShareId).Distinct().Count() != shares.Count)
            throw new ArgumentException("Invalid split or allocation.");

        var lineIds = lines.Select(l => l.OrderItemId).ToHashSet();
        if (!lineIds.SetEquals(shares.SelectMany(s => s.Allocations).Select(a => a.OrderItemId)))
            throw new ArgumentException("Allocate every billed item and no foreign items.");

        var weights = shares.ToDictionary(s => s.ShareId, _ => 0m);
        foreach (var line in lines)
        {
            var allocations = shares.SelectMany(s => s.Allocations
                .Where(a => a.OrderItemId == line.OrderItemId)
                .Select(a => (s.ShareId, a.Portions))).ToList();
            var portions = allocations.Sum(a => (long)a.Portions);
            foreach (var allocation in allocations)
                weights[allocation.ShareId] += line.LineTotal * allocation.Portions / portions;
        }
        var subtotal = weights.Values.Sum();
        var cents = decimal.ToInt64(total * 100m);
        var raw = weights.ToDictionary(w => w.Key, w => cents * (w.Value / subtotal));
        var assigned = raw.ToDictionary(w => w.Key, w => decimal.ToInt64(decimal.Floor(w.Value)));
        var remainder = cents - assigned.Values.Sum();
        if (remainder < 0 || remainder > shares.Count)
            throw new ArgumentException("Cannot allocate bill total safely.");
        foreach (var id in raw.OrderByDescending(w => w.Value - assigned[w.Key])
                     .ThenBy(w => w.Key).Take((int)remainder).Select(w => w.Key).ToList())
            assigned[id]++;
        if (assigned.Values.Any(c => c <= 0))
            throw new ArgumentException("Each share must have a positive amount.");
        return shares.OrderBy(s => s.ShareId).Select(s => new BillShareDto(s.ShareId,
            assigned[s.ShareId] / 100m, s.Allocations.OrderBy(a => a.OrderItemId).ToList(), false)).ToList();
    }
}
