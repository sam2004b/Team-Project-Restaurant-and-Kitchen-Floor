using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Data;
using Restaurant.Api.Dtos.Orders;
using Restaurant.Api.Models;

namespace Restaurant.Api.Services.Orders;

/// <summary>
/// Read-only projections for waiter order composer and durable kitchen feed.
/// Restaurant and membership come only from validated staff-session claims.
/// </summary>
public sealed class OrderDetailsQueryService
{
    private readonly RestaurantDbContext _db;

    public OrderDetailsQueryService(RestaurantDbContext db) => _db = db;

    public async Task<OrderDetailsDto?> GetForWaiterAsync(
        int restaurantId, int membershipId, int orderId,
        CancellationToken ct = default)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .Where(o =>
                o.RestaurantId == restaurantId &&
                o.Id == orderId &&
                (o.OrderType == RestaurantOrderTypes.Takeaway
                    ? o.CreatedByStaffMembershipId == membershipId
                    : _db.TableStaffAssignments.Any(a =>
                        a.RestaurantId == restaurantId &&
                        a.DiningTableId == o.DiningTableId &&
                        a.StaffMembershipId == membershipId &&
                        a.DiningTable.IsActive &&
                        a.StaffMembership.RestaurantId == restaurantId &&
                        a.StaffMembership.Role == StaffRoleNames.Waiter &&
                        a.StaffMembership.Status == MembershipStatus.Active)))
            .SingleOrDefaultAsync(ct);

        return order is null ? null : Project(order);
    }

    public async Task<List<OrderDetailsDto>> GetKitchenFeedAsync(
        int restaurantId, CancellationToken ct = default)
    {
        // Backwards-compatible order feed: show submitted lines only, never
        // pending additions. Closed orders remain visible to the kitchen.
        var orders = await _db.Orders.AsNoTracking()
            .Where(o => o.RestaurantId == restaurantId &&
                        o.SentAtUtc != null &&
                        o.Items.Any(i => i.KitchenSubmissionId != null))
            .Include(o => o.Items)
            .OrderBy(o => o.SentAtUtc)
            .ThenBy(o => o.Id).ToListAsync(ct);

        return orders.Select(o => Project(o, submittedOnly: true)).ToList();
    }

    public async Task<OrderDetailsDto?> GetKitchenOrderAsync(
        int restaurantId, int orderId, CancellationToken ct = default)
    {
        var order = await _db.Orders.AsNoTracking()
            .Include(o => o.Items)
            .SingleOrDefaultAsync(o =>
                o.RestaurantId == restaurantId &&
                o.Id == orderId &&
                o.Items.Any(i => i.KitchenSubmissionId != null), ct);
        return order is null ? null : Project(order, submittedOnly: true);
    }

    public async Task<List<KitchenSubmissionDto>> GetKitchenSubmissionsAsync(
        int restaurantId, int? orderId = null, CancellationToken ct = default)
    {
        var submissionQuery = _db.KitchenSubmissions.AsNoTracking()
            .Where(s => s.RestaurantId == restaurantId &&
                        s.Order.RestaurantId == restaurantId &&
                        s.Items.Any() &&
                        (!orderId.HasValue || s.OrderId == orderId.Value))
            .Include(s => s.Order)
                .ThenInclude(o => o.DiningTable)
            .Include(s => s.Items);

        // Per-order batches use their persisted sequence; the restaurant-wide
        // feed uses chronological send time and an ID tie-breaker.
        var submissions = orderId.HasValue
            ? await submissionQuery.OrderBy(s => s.SequenceNumber)
                .ThenBy(s => s.Id).ToListAsync(ct)
            : await submissionQuery.OrderBy(s => s.SentAtUtc)
                .ThenBy(s => s.Id).ToListAsync(ct);

        return submissions.Select(s => new KitchenSubmissionDto(
            s.Id, s.OrderId, s.Order.DiningTableId, s.SentAtUtc,
            s.Items.OrderBy(i => i.SequenceNumber).ThenBy(i => i.Id)
                .Select(ProjectItem).ToList(),
            s.Order.SeatNumber,
            s.Order.DiningTable?.TableNumber,
            s.Order.OrderType
        )).ToList();
    }

    // Chef endpoints use only these scoped methods. Existing restaurant-wide
    // projections are retained for authorized waiter workflows and internal callers.
    public async Task<List<OrderDetailsDto>> GetCookFeedAsync(
        int restaurantId, int membershipId, CancellationToken ct = default)
    {
        var items = await _db.CookVisibleItems(restaurantId, membershipId)
            .AsNoTracking().Include(i => i.Order)
            .Where(i => i.Order.SentAtUtc != null).ToListAsync(ct);
        return items.GroupBy(i => i.OrderId)
            .Select(g => Project(g.First().Order, scopedItems: g))
            .OrderBy(o => o.SentAtUtc).ThenBy(o => o.Id).ToList();
    }

    public async Task<OrderDetailsDto?> GetCookOrderAsync(
        int restaurantId, int membershipId, int orderId, CancellationToken ct = default)
    {
        var items = await _db.CookVisibleItems(restaurantId, membershipId)
            .AsNoTracking().Include(i => i.Order)
            .Where(i => i.OrderId == orderId).ToListAsync(ct);
        return items.Count == 0 ? null : Project(items[0].Order, scopedItems: items);
    }

    public async Task<List<KitchenSubmissionDto>> GetCookSubmissionsAsync(
        int restaurantId, int membershipId, int? orderId = null, CancellationToken ct = default)
    {
        var items = await _db.CookVisibleItems(restaurantId, membershipId)
            .AsNoTracking()
            .Include(i => i.Order).ThenInclude(o => o.DiningTable)
            .Include(i => i.KitchenSubmission)
            .Where(i => i.KitchenSubmission!.RestaurantId == restaurantId
                && (!orderId.HasValue || i.OrderId == orderId.Value))
            .ToListAsync(ct);

        var groups = items.GroupBy(i => i.KitchenSubmissionId!.Value);
        var ordered = orderId.HasValue
            ? groups.OrderBy(g => g.First().KitchenSubmission!.SequenceNumber).ThenBy(g => g.Key)
            : groups.OrderBy(g => g.First().KitchenSubmission!.SentAtUtc).ThenBy(g => g.Key);
        return ordered.Select(g =>
        {
            var first = g.First();
            return new KitchenSubmissionDto(g.Key, first.OrderId, first.Order.DiningTableId,
                first.KitchenSubmission!.SentAtUtc,
                g.OrderBy(i => i.SequenceNumber).ThenBy(i => i.Id).Select(ProjectItem).ToList(),
                first.Order.SeatNumber, first.Order.DiningTable?.TableNumber, first.Order.OrderType);
        }).ToList();
    }

    public async Task<List<KitchenSubmissionDto>?> GetForWaiterSubmissionsAsync(
        int restaurantId, int membershipId, int orderId,
        CancellationToken ct = default)
    {
        // Reuse the same membership and current-table-assignment check as Details.
        if (await GetForWaiterAsync(restaurantId, membershipId, orderId, ct) is null)
            return null;
        return await GetKitchenSubmissionsAsync(restaurantId, orderId, ct);
    }

    private static OrderItemDetailsDto ProjectItem(RestaurantOrderItem i) =>
        new(i.Id, i.DishId, i.DishNameSnapshot, i.UnitPriceSnapshot,
            i.Quantity, i.SpecialRequest, i.KitchenSubmissionId,
            i.PreparationStatus == DishPreparationStates.Pending
                ? "New" : i.PreparationStatus,
            i.PreparationStartedAtUtc, i.ReadyAtUtc,
            i.ServiceStatus, i.ServedAtUtc);

    private static OrderDetailsDto Project(RestaurantOrder order,
        bool submittedOnly = false, IEnumerable<RestaurantOrderItem>? scopedItems = null) =>
        new(
            order.Id,
            order.RestaurantId,
            order.DiningTableId,
            order.CreatedByStaffMembershipId,
            order.Status,
            order.CreatedAtUtc,
            order.SentAtUtc,
            (scopedItems ?? order.Items).Where(i => !submittedOnly || i.KitchenSubmissionId != null)
                .OrderBy(i => i.SequenceNumber).ThenBy(i => i.Id)
                .Select(ProjectItem).ToList(),
            order.PaidAtUtc,
            order.SeatNumber,
            order.OrderType);
}
