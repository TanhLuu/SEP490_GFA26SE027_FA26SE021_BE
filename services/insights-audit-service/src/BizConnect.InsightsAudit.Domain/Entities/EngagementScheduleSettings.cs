namespace BizConnect.InsightsAudit.Domain.Entities;

/// <summary>Platform-wide schedule of the member classification run, chosen by Super Admin (a single row).</summary>
public sealed class EngagementScheduleSettings
{
    public const int SingletonId = 1;
    public int SettingsId { get; set; } = SingletonId;
    public bool Enabled { get; set; }
    /// <summary>Hours between runs; a multiple of 24 runs on whole days at <see cref="RunAtHour"/> (Vietnam time).</summary>
    public int IntervalHours { get; set; }
    public int RunAtHour { get; set; }
    public DateTimeOffset? LastRunAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedByAccountId { get; set; }
    public int Version { get; set; }
}
