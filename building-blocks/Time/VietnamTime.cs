namespace BizConnect.Time;

/// <summary>Business calendar boundaries; stored/API instants remain UTC.</summary>
public static class VietnamTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(7);
    public static DateTimeOffset Local(DateTimeOffset instant) => instant.ToOffset(Offset);
    public static DateTimeOffset DayStart(DateTimeOffset instant)
    {
        var local = Local(instant);
        return new DateTimeOffset(local.Year, local.Month, local.Day, 0, 0, 0, Offset).ToUniversalTime();
    }
    public static (DateTimeOffset Start, DateTimeOffset End) Month(DateTimeOffset instant)
    {
        var local = Local(instant);
        var start = new DateTimeOffset(local.Year, local.Month, 1, 0, 0, 0, Offset);
        return (start.ToUniversalTime(), start.AddMonths(1).ToUniversalTime());
    }
    public static bool IsDayStart(DateTimeOffset instant) => Local(instant).TimeOfDay == TimeSpan.Zero;
    public static DateTimeOffset AddMonths(DateTimeOffset instant, int months) => Local(instant).AddMonths(months).ToUniversalTime();
    public static DateTimeOffset AddYears(DateTimeOffset instant, int years) => Local(instant).AddYears(years).ToUniversalTime();
}
