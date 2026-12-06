namespace Parko.Services;

public static class ParkingPricing
{
    public const int FreeMinutes = 15;
    public const int ExitGraceMinutes = FreeMinutes;
    public const decimal StandardFirstPeriodRate = 1.20m;
    public const decimal StandardSecondPeriodRate = 1.00m;
    public const decimal StandardTwelveHourRate = 12.00m;
    public const decimal OvertimePerMinuteRate = 0.02m;
    public const int StandardFirstPeriodHours = 6;
    public const int StandardSecondPeriodHours = 6;
    public const int StandardTwelveHourPeriodHours = StandardFirstPeriodHours + StandardSecondPeriodHours;

    public static decimal Calculate(double totalMinutes)
    {
        var minutes = Math.Max(0d, totalMinutes);
        if (minutes <= FreeMinutes)
        {
            return 0m;
        }

        var billableMinutes = (decimal)(minutes - FreeMinutes);
        if (billableMinutes <= 0m)
        {
            return 0m;
        }

        var sixHourThresholdMinutes = StandardFirstPeriodHours * 60m;
        var twelveHourThresholdMinutes = StandardTwelveHourPeriodHours * 60m;

        if (minutes <= (double)sixHourThresholdMinutes)
        {
            return CeilToHours(billableMinutes) * StandardFirstPeriodRate;
        }

        // Once the stay passes six hours, apply the lower hourly rate to the full billable stay.
        if (minutes <= (double)twelveHourThresholdMinutes)
        {
            return CeilToHours(billableMinutes) * StandardSecondPeriodRate;
        }

        return decimal.Ceiling((decimal)minutes / twelveHourThresholdMinutes) * StandardTwelveHourRate;
    }

    public static decimal CalculateOvertime(double minutes)
    {
        var billableMinutes = Math.Ceiling(Math.Max(0d, minutes));
        return (decimal)billableMinutes * OvertimePerMinuteRate;
    }

    private static decimal CeilToHours(decimal totalMinutes)
        => decimal.Ceiling(totalMinutes / 60m);

}
