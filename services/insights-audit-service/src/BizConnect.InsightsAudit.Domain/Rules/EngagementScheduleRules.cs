using BizConnect.InsightsAudit.Domain.Entities;

namespace BizConnect.InsightsAudit.Domain.Rules;

public static class EngagementScheduleRules
{
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);

    public static void Validate(int intervalHours, int runAtHour) =>
        ReportingRules.Require(intervalHours is >= 1 and <= 168 && runAtHour is >= 0 and <= 23, "INVALID_SCHEDULE");

    /// <summary>
    /// Whole-day intervals run at <c>RunAtHour</c> Vietnam time, N days after the previous run's day (first run: today);
    /// shorter intervals run that many hours after the previous run (first run: at once). Null when the schedule is off.
    /// </summary>
    public static DateTimeOffset? NextRunAt(EngagementScheduleSettings settings, DateTimeOffset now)
    {
        if (!settings.Enabled) return null;
        if (settings.IntervalHours % 24 != 0)
            return settings.LastRunAt?.AddHours(settings.IntervalHours) ?? now;
        var from = (settings.LastRunAt ?? now).ToOffset(Vietnam);
        var day = new DateTimeOffset(from.Year, from.Month, from.Day, settings.RunAtHour, 0, 0, Vietnam);
        return (settings.LastRunAt is null ? day : day.AddDays(settings.IntervalHours / 24)).ToUniversalTime();
    }

    public static bool IsDue(EngagementScheduleSettings settings, DateTimeOffset now) => NextRunAt(settings, now) is { } next && next <= now;

    public static void Change(EngagementScheduleSettings settings, bool enabled, int intervalHours, int runAtHour, int expectedVersion,
        Guid actor, DateTimeOffset now)
    {
        Validate(intervalHours, runAtHour);
        ReportingRules.Require(settings.Version == expectedVersion, "SCHEDULE_VERSION_CONFLICT", InsightsFailureKind.Conflict);
        (settings.Enabled, settings.IntervalHours, settings.RunAtHour) = (enabled, intervalHours, runAtHour);
        (settings.UpdatedAt, settings.UpdatedByAccountId) = (now, actor);
        settings.Version++;
    }
}
