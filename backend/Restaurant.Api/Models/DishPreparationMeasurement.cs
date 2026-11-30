namespace Restaurant.Api.Models;

/// <summary>Calculated preparation measurement for a single order item.</summary>
public sealed record DishPreparationMeasurement(
    double? DurationSeconds,
    string Status,
    bool HasInconsistentTimestamps,
    string? ValidationError);
