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

    /// <summary>
    /// A run counts as done unless no association was classified and some were skipped only because a source was briefly
    /// unavailable (typically the whole stack still starting after the host woke up): then it is retried on the next poll
    /// instead of waiting a full interval.
    /// </summary>
    public static bool CompletesRun(int classified, int unavailable) => classified > 0 || unavailable == 0;

    public static void Change(EngagementScheduleSettings settings, bool enabled, int intervalHours, int runAtHour,
        decimal? threshold, int expectedVersion)
    {
        Validate(intervalHours, runAtHour);
        ReportingRules.Require(threshold is null or (>= 0.05m and <= 0.95m), "INVALID_ENGAGEMENT_THRESHOLD");
        ReportingRules.Require(settings.Version == expectedVersion, "SCHEDULE_VERSION_CONFLICT", InsightsFailureKind.Conflict);
        (settings.Enabled, settings.IntervalHours, settings.RunAtHour) = (enabled, intervalHours, runAtHour);
        settings.Threshold = threshold is { } value ? Math.Round(value, 2) : null;
        settings.Version++;
    }
}
