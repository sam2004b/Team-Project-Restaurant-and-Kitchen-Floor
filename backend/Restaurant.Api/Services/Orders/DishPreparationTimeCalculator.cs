using Restaurant.Api.Models;

namespace Restaurant.Api.Services.Orders;

/// <summary>Calculates and validates individual dish preparation times.</summary>
public static class DishPreparationTimeCalculator
{
    public static DishPreparationMeasurement Calculate(
        string preparationStatus, DateTime? startedAtUtc, DateTime? readyAtUtc)
    {
        if (startedAtUtc.HasValue && readyAtUtc.HasValue &&
            readyAtUtc.Value < startedAtUtc.Value)
            return Invalid("Ready timestamp is earlier than the preparation start.");

        switch (preparationStatus)
        {
            case DishPreparationStates.Pending:
                return startedAtUtc.HasValue || readyAtUtc.HasValue
                    ? Invalid("A pending dish must not have preparation timestamps.")
                    : new(null, "NotStarted", false, null);
            case DishPreparationStates.Preparing:
                return !startedAtUtc.HasValue || readyAtUtc.HasValue
                    ? Invalid("A preparing dish must have only a start timestamp.")
                    : new(null, "InProgress", false, null);
            case DishPreparationStates.Ready:
                if (!startedAtUtc.HasValue || !readyAtUtc.HasValue)
                    return Invalid("A ready dish must have both preparation timestamps.");
                return new((readyAtUtc.Value - startedAtUtc.Value).TotalSeconds,
                    "Completed", false, null);
            default:
                return Invalid("Unknown preparation status.");
        }
    }

    private static DishPreparationMeasurement Invalid(string error) =>
        new(null, "Invalid", true, error);
}
