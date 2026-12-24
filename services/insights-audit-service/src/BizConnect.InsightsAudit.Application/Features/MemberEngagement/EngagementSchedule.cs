using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement;

/// <param name="Threshold">The alert threshold shared by every association; null uses the one suggested by training.</param>
public sealed record EngagementScheduleView(bool Enabled, int IntervalHours, int RunAtHour, DateTimeOffset? LastRunAt,
    DateTimeOffset? NextRunAt, int Version, double? Threshold)
{
    public static EngagementScheduleView From(EngagementScheduleSettings s, DateTimeOffset now) =>
        new(s.Enabled, s.IntervalHours, s.RunAtHour, s.LastRunAt, EngagementScheduleRules.NextRunAt(s, now), s.Version, (double?)s.Threshold);
}

public sealed record EngagementScheduleChange(bool Enabled, int IntervalHours, int RunAtHour, int Version, double? Threshold);

public interface IEngagementScheduleStore
{
    Task<EngagementScheduleSettings> GetAsync(CancellationToken ct);
    /// <summary>Saves a change made to the settings read by <see cref="GetAsync"/> (optimistic on Version).</summary>
    Task SaveAsync(EngagementScheduleSettings settings, CancellationToken ct);
    Task MarkRunAsync(DateTimeOffset at, CancellationToken ct);
}
