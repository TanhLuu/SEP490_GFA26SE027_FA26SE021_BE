using BizConnect.InsightsAudit.Domain.Entities;

namespace BizConnect.InsightsAudit.Domain.Rules;

public static class EngagementTenantRules
{
    public const decimal MinThreshold = 0.05m, MaxThreshold = 0.95m;

    /// <summary>Until an administrator chooses: nothing shared, the shared model's threshold.</summary>
    public static EngagementTenantSettings Default(Guid tenant) => new() { TenantId = tenant, ShareForTraining = false, Threshold = null, Version = 0 };

    public static void Change(EngagementTenantSettings settings, bool share, decimal? threshold, int expectedVersion, Guid actor, DateTimeOffset now)
    {
        ReportingRules.Require(threshold is null or (>= MinThreshold and <= MaxThreshold), "INVALID_ENGAGEMENT_THRESHOLD");
        ReportingRules.Require(settings.Version == expectedVersion, "ENGAGEMENT_SETTINGS_CONFLICT", InsightsFailureKind.Conflict);
        settings.ShareForTraining = share;
        settings.Threshold = threshold is { } value ? Math.Round(value, 2) : null;
        (settings.UpdatedAt, settings.UpdatedByAccountId) = (now, actor);
        settings.Version++;
    }
}
