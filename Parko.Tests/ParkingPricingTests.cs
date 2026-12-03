using Parko.Services;
using Xunit;

namespace Parko.Tests;

public class ParkingPricingTests
{
    [Theory]
    [InlineData(-10, false, 0)]
    [InlineData(0, false, 0)]
    [InlineData(15, false, 0)]
    [InlineData(16, false, 1.20)]
    [InlineData(75, false, 1.20)]
    [InlineData(76, false, 2.40)]
    [InlineData(375, false, 7.20)]
    [InlineData(376, false, 8.20)]
    [InlineData(735, false, 13.20)]
    [InlineData(736, false, 25.20)]
    [InlineData(2176, false, 37.20)]
    [InlineData(16, true, 1.20)]
    [InlineData(76, true, 2.40)]
    public void Calculate_applies_free_time_and_rate_periods(double minutes, bool vip, decimal expected)
        => Assert.Equal(expected, ParkingPricing.Calculate(minutes, vip));

    [Theory]
    [InlineData(15, 0)]
    [InlineData(16, 1.20)]
    [InlineData(76, 2.40)]
    public void Parking_service_price_uses_shared_pricing(double minutes, decimal expected)
        => Assert.Equal(expected, ParkingService.Price(minutes));
}
