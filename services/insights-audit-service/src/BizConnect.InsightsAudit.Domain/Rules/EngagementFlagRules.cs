using BizConnect.InsightsAudit.Domain.Enums;

namespace BizConnect.InsightsAudit.Domain.Rules;

/// <summary>Thirty-day counts of one member (null = the activity did not apply) and the previous thirty days.</summary>
public sealed record MemberSignals(Guid CompanyId, int? EventsAttended, int? CommunityParticipations, int? B2BPostsPublished,
    int? B2BConnectionsMade, int PreviousTotal, int? DaysToTermEnd, bool AlreadyRenewed)
{
    public int CurrentTotal => (EventsAttended ?? 0) + (CommunityParticipations ?? 0) + (B2BPostsPublished ?? 0) + (B2BConnectionsMade ?? 0);
    public bool AnyApplicable => EventsAttended is not null || CommunityParticipations is not null || B2BPostsPublished is not null || B2BConnectionsMade is not null;
}

public static class EngagementFlagRules
{
    public const string AlreadyRenewed = "ALREADY_RENEWED";
    public const string NoApplicableActivity = "NO_APPLICABLE_ACTIVITY";
    public const int ExpiringWithinDays = 30;
    public const int MaxMembersPerClassification = 200;
    public static readonly TimeSpan MinimumRerunInterval = TimeSpan.FromMinutes(10);

    /// <summary>Members the model need not see: a renewed member is fine, one with nothing to take part in cannot be judged.</summary>
    public static (EngagementClassification Classification, string Reason)? Decided(MemberSignals signals) =>
        signals.AlreadyRenewed ? (EngagementClassification.NORMAL, AlreadyRenewed)
        : !signals.AnyApplicable ? (EngagementClassification.INSUFFICIENT_DATA, NoApplicableActivity)
        : null;

    /// <summary>Alert only on the change into "needs attention", so a member stays flagged without repeated alerts.</summary>
    public static bool NewlyNeedsAttention(EngagementClassification? previous, EngagementClassification current) =>
        current == EngagementClassification.NEEDS_ATTENTION && previous != EngagementClassification.NEEDS_ATTENTION;

    public static DateOnly PeriodDate(DateTimeOffset now) => DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromHours(7)).DateTime);

    /// <summary>
    /// A manual rerun is refused shortly after the previous evaluation (each run reads every member's sources),
    /// unless the association changed its classification settings since then: the new settings apply at once.
    /// </summary>
    public static void EnsureCanRerun(DateTimeOffset? lastEvaluatedAt, DateTimeOffset now, DateTimeOffset? settingsChangedAt = null) =>
        ReportingRules.Require(lastEvaluatedAt is null || now - lastEvaluatedAt.Value >= MinimumRerunInterval
            || settingsChangedAt > lastEvaluatedAt, "ENGAGEMENT_EVALUATION_TOO_SOON", InsightsFailureKind.RateLimited);
}
