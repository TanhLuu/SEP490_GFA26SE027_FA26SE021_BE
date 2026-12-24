namespace BizConnect.InsightsAudit.Domain.Entities;

/// <summary>Platform-wide schedule and alert threshold of the member classification, chosen by Super Admin (a single row).</summary>
public sealed class EngagementScheduleSettings
{
    public const int SingletonId = 1;
    public int SettingsId { get; set; } = SingletonId;
    public bool Enabled { get; set; }
    /// <summary>Hours between runs; a multiple of 24 runs on whole days at <see cref="RunAtHour"/> (Vietnam time).</summary>
    public int IntervalHours { get; set; }
    public int RunAtHour { get; set; }
    /// <summary>A member at or above this non-renewal probability needs attention; null uses the one suggested by training.</summary>
    public decimal? Threshold { get; set; }
    public DateTimeOffset? LastRunAt { get; set; }
    public int Version { get; set; }
}
