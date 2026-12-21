namespace Restaurant.Api.Dtos.Reports;

/// <summary>One submitted order line is one record; only valid completed lines are samples.</summary>
public sealed record PreparationAnalyticsMetrics(
    int RecordCount,
    int SampleCount,
    int InProgressCount,
    int NotStartedCount,
    int InvalidCount,
    double TotalDurationSeconds,
    double? AverageDurationSeconds);

public sealed record PreparationStationAnalytics(
    int? StationId, string StationName, PreparationAnalyticsMetrics Metrics);

public sealed record PreparationDishAnalytics(
    int DishId, string DishName, PreparationAnalyticsMetrics Metrics);

public sealed record PreparationShiftAnalytics(
    string Shift, PreparationAnalyticsMetrics Metrics);

public sealed record PreparationAnalyticsResponse(
    int RestaurantId,
    DateOnly FromDate,
    DateOnly ThroughDate,
    string TimeZoneId,
    DateTime StartUtc,
    DateTime EndUtc,
    PreparationAnalyticsMetrics Totals,
    IReadOnlyList<PreparationStationAnalytics> ByStation,
    IReadOnlyList<PreparationDishAnalytics> ByDish,
    IReadOnlyList<PreparationShiftAnalytics> ByShift);
