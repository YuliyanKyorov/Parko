using Parko.Services;
using Xunit;

namespace Parko.Tests;

public class ParkingPricingTests
{
    [Theory]
    [InlineData(-10, 0)]
    [InlineData(0, 0)]
    [InlineData(15, 0)]
    [InlineData(16, 1.20)]
    [InlineData(75, 1.20)]
    [InlineData(76, 2.40)]
    [InlineData(120, 2.40)]
    [InlineData(240, 4.80)]
    [InlineData(360, 7.20)]
    [InlineData(361, 6.00)]
    [InlineData(420, 7.00)]
    [InlineData(480, 8.00)]
    [InlineData(720, 12.00)]
    [InlineData(721, 24.00)]
    [InlineData(900, 24.00)]
    [InlineData(1441, 36.00)]
    [InlineData(375, 6.00)]
    [InlineData(376, 7.00)]
    [InlineData(735, 24.00)]
    [InlineData(736, 24.00)]
    [InlineData(2176, 48.00)]
    public void Calculate_applies_free_time_and_rate_periods(double minutes, decimal expected)
        => Assert.Equal(expected, ParkingPricing.Calculate(minutes));

    [Theory]
    [InlineData(15, 0)]
    [InlineData(16, 1.20)]
    [InlineData(76, 2.40)]
    public void Parking_service_price_uses_shared_pricing(double minutes, decimal expected)
        => Assert.Equal(expected, ParkingService.Price(minutes));
}
