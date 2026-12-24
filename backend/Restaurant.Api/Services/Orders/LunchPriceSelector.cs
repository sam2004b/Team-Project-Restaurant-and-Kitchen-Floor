using Restaurant.Api.Models;

namespace Restaurant.Api.Services.Orders;

/// <summary>Evaluates the US-28 rule at the server's order-line creation instant.</summary>
public static class LunchPriceSelector
{
    /// <summary>
    /// Returns false if a configured lunch rule cannot be evaluated because the
    /// restaurant has no valid time zone. Unconfigured dishes use regular price.
    /// </summary>
    public static bool TrySelect(
        Dish dish, string? timeZoneId, DateTimeOffset addedAt, out decimal unitPrice) =>
        TrySelect(dish, timeZoneId, addedAt, out unitPrice, out _);

    public static bool TrySelect(
        Dish dish, string? timeZoneId, DateTimeOffset addedAt,
        out decimal unitPrice, out bool isLunchPrice)
    {
        unitPrice = dish.Price;
        isLunchPrice = false;
        if (dish.LunchPrice is not decimal lunchPrice ||
            dish.LunchStartTime is not TimeOnly start ||
            dish.LunchEndTime is not TimeOnly end ||
            dish.LunchDays is not { Length: > 0 } days)
            return true;

        if (string.IsNullOrWhiteSpace(timeZoneId))
            return false;

        TimeZoneInfo zone;
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }

        // Conversion from an actual instant handles DST and local date rollover.
        var local = TimeZoneInfo.ConvertTime(addedAt, zone);
        int isoDay = local.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)local.DayOfWeek;
        var localTime = TimeOnly.FromDateTime(local.DateTime);

        if (days.Contains(isoDay) && localTime >= start && localTime < end)
        {
            unitPrice = lunchPrice;
            isLunchPrice = true;
        }

        return true;
    }
}
