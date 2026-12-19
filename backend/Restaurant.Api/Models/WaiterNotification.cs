namespace Restaurant.Api.Models;

/// <summary>One durable order-level ready notification for its responsible waiter.</summary>
public sealed class WaiterNotification
{
    public int Id { get; set; }
    public int RestaurantId { get; set; }
    public int? DiningTableId { get; set; }
    public int OrderId { get; set; }
    // Retained as an optional legacy reference; new notifications are order-level.
    public int? OrderItemId { get; set; }
    public int WaiterStaffMembershipId { get; set; }

    public RestaurantOrder Order { get; set; } = null!;
    public RestaurantOrderItem? OrderItem { get; set; }
    public StaffMembership WaiterStaffMembership { get; set; } = null!;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAtUtc { get; set; }
    public bool IsRead => ReadAtUtc.HasValue;
}
