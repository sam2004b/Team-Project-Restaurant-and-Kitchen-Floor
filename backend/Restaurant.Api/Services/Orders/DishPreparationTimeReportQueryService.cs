
using Microsoft.EntityFrameworkCore;
using Restaurant.Api.Data;

namespace Restaurant.Api.Services.Orders;

public sealed class DishPreparationTimeReportQueryService
{
    private readonly RestaurantDbContext _db;

    public DishPreparationTimeReportQueryService(RestaurantDbContext db)
    {
        _db = db;
    }

    public async Task<object> GetAsync(
        int restaurantId,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken ct = default)
    {
        var query = _db.OrderItems
            .AsNoTracking()
            .Where(item =>
                item.Order.RestaurantId == restaurantId &&
                item.KitchenSubmissionId != null);

        if (fromUtc.HasValue)
        {
            query = query.Where(item =>
                (item.PreparationStartedAtUtc ?? item.CreatedAtUtc)
                >= fromUtc.Value);
        }

        if (toUtc.HasValue)
        {
            query = query.Where(item =>
                (item.PreparationStartedAtUtc ?? item.CreatedAtUtc)
                <= toUtc.Value);
        }

        var rows = await query
            .OrderBy(item => item.OrderId)
            .ThenBy(item => item.SequenceNumber)
            .ThenBy(item => item.Id)
            .Select(item => new
            {
                orderItemId = item.Id,
                orderId = item.OrderId,
                item.DishId,
                dishName = item.DishNameSnapshot,
                tableNumber = item.Order.DiningTable == null ? (int?)null : item.Order.DiningTable.TableNumber,
                item.Quantity,
                item.PreparationStatus,
                item.PreparationStartedAtUtc,
                item.ReadyAtUtc,
                item.CreatedAtUtc
            })
            .ToListAsync(ct);

        var measurements = rows.Select(item =>
        {
            var measurement = DishPreparationTimeCalculator.Calculate(
                item.PreparationStatus,
                item.PreparationStartedAtUtc,
                item.ReadyAtUtc);

            return new
            {
                item.orderItemId,
                item.orderId,
                item.DishId,
                item.dishName,
                item.tableNumber,
                item.Quantity,
                item.PreparationStatus,
                item.PreparationStartedAtUtc,
                item.ReadyAtUtc,

                preparationDurationSeconds =
                    measurement.DurationSeconds,

                preparationMeasurementStatus =
                    measurement.Status,

                hasInconsistentTimestamps =
                    measurement.HasInconsistentTimestamps,

                preparationValidationError =
                    measurement.ValidationError
            };
        }).ToList();

        var completedDurations = measurements
            .Where(item =>
                item.preparationMeasurementStatus == "Completed")
            .Select(item =>
                item.preparationDurationSeconds!.Value)
            .ToList();

        return new
        {
            restaurantId,
            fromUtc,
            toUtc,

            totalItems = measurements.Count,

            completedItems = measurements.Count(item =>
                item.preparationMeasurementStatus == "Completed"),

            inProgressItems = measurements.Count(item =>
                item.preparationMeasurementStatus == "InProgress"),

            notStartedItems = measurements.Count(item =>
                item.preparationMeasurementStatus == "NotStarted"),

            invalidItems = measurements.Count(item =>
                item.preparationMeasurementStatus == "Invalid"),

            averagePreparationDurationSeconds =
                completedDurations.Count == 0
                    ? (double?)null
                    : completedDurations.Average(),

            items = measurements
        };
    }
}
