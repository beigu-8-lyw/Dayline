using Dayline.Domain.Entities;

namespace Dayline.Domain.Services;

public static class CycleCalculator
{
    // Recalculate from the original anchor to avoid drift after short months.
    public static DateOnly? Next(RecurrenceRule r, DateOnly after)
    {
        var origin = r.StartDate;
        if (after < origin) return origin <= (r.EndDate ?? DateOnly.MaxValue) ? origin : null;
        var distance = r.Frequency switch
        {
            "DAILY" => after.DayNumber - origin.DayNumber,
            "WEEKLY" => (after.DayNumber - origin.DayNumber) / 7,
            "MONTHLY" => (after.Year - origin.Year) * 12 + after.Month - origin.Month,
            "YEARLY" => after.Year - origin.Year,
            _ => throw new ArgumentException("Unknown frequency")
        };
        try
        {
            for (int step = distance / r.IntervalCount; ; step++)
            {
                int n = checked(step * r.IntervalCount);
                var date = r.Frequency switch
                {
                    "MONTHLY" => origin.AddMonths(n),
                    "YEARLY" => origin.AddYears(n),
                    "WEEKLY" => origin.AddDays(checked(7 * n)),
                    _ => origin.AddDays(n)
                };
                if (date > after) return date > r.EndDate ? null : date;
            }
        }
        catch (Exception e) when (e is ArgumentOutOfRangeException or OverflowException) { return null; }
    }
}
