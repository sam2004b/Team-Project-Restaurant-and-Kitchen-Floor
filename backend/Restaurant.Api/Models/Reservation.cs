namespace Restaurant.Api.Models;

/// <summary>A restaurant-scoped booking for a single dining table.</summary>
public sealed class Reservation
{
    public int Id { get; set; }
    public int RestaurantId { get; set; }
    public int DiningTableId { get; set; }
    public DiningTable DiningTable { get; set; } = null!;
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public int PartySize { get; set; }
    public string Status { get; set; } = ReservationStates.Confirmed;
}

public static class ReservationStates
{
    public const string Confirmed = "Confirmed";
    public const string Cancelled = "Cancelled";
    public const string Completed = "Completed";
}
