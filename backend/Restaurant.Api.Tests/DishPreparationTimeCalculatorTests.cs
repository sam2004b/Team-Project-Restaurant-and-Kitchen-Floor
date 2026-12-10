using Restaurant.Api.Models;
using Restaurant.Api.Services.Orders;
using Xunit;

namespace Restaurant.Api.Tests;

public sealed class DishPreparationTimeCalculatorTests
{
    private static readonly DateTime Start = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("Ready", 0, 480, 480, "Completed", false)]
    [InlineData("Ready", 120, 840, 720, "Completed", false)]
    [InlineData("Preparing", 0, null, null, "InProgress", false)]
    [InlineData("Pending", null, null, null, "NotStarted", false)]
    [InlineData("Ready", 480, 0, null, "Invalid", true)]
    [InlineData("Ready", null, 480, null, "Invalid", true)]
    [InlineData("Ready", 0, null, null, "Invalid", true)]
    [InlineData("Ready", 0, 0, 0, "Completed", false)]
    [InlineData("Pending", 0, null, null, "Invalid", true)]
    [InlineData("Pending", null, 480, null, "Invalid", true)]
    [InlineData("Preparing", null, null, null, "Invalid", true)]
    [InlineData("Preparing", 0, 480, null, "Invalid", true)]
    [InlineData("Unknown", null, null, null, "Invalid", true)]
    public void Calculate_HandlesPreparationStates(
        string status, int? startOffset, int? readyOffset,
        int? expectedSeconds, string expectedStatus, bool invalid)
    {
        var result = DishPreparationTimeCalculator.Calculate(status,
            startOffset.HasValue ? Start.AddSeconds(startOffset.Value) : null,
            readyOffset.HasValue ? Start.AddSeconds(readyOffset.Value) : null);

        Assert.Equal((double?)expectedSeconds, result.DurationSeconds);
        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(invalid, result.HasInconsistentTimestamps);
        if (invalid)
            Assert.False(string.IsNullOrWhiteSpace(result.ValidationError));
        else
            Assert.Null(result.ValidationError);
    }
}
