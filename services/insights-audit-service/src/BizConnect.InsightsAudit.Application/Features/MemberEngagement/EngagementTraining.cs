using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement;

public sealed record EngagementTenantSettingsView(bool ShareForTraining, double? Threshold, DateTimeOffset? UpdatedAt, int Version);
public sealed record EngagementTenantSettingsChange(bool ShareForTraining, double? Threshold, int Version);

public interface IEngagementTenantSettingsStore
{
    /// <summary>Stored settings, or null before the association ever chose.</summary>
    Task<EngagementTenantSettings?> FindAsync(Guid tenant, CancellationToken ct);
    Task SaveAsync(EngagementTenantSettings settings, bool isNew, CancellationToken ct);
    Task<IReadOnlyList<Guid>> SharingTenantsAsync(CancellationToken ct);
}

/// <summary>Classification history of consenting associations, the raw material of the shared model's training data.</summary>
public interface IEngagementTrainingSource
{
    Task<IReadOnlyList<MemberEngagementFlag>> FlagsAsync(IReadOnlyList<Guid> tenants, DateOnly since, CancellationToken ct);
}

public sealed record EngagementRenewalOutcome(Guid TenantId, Guid CompanyId, Guid MembershipId, Guid SubscriptionId,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, int NonRenewal);
public interface IEngagementRenewalOutcomes
{
    Task<IReadOnlyList<EngagementRenewalOutcome>> ReadAsync(Guid tenant, DateTimeOffset since, DateTimeOffset asOf, CancellationToken ct);
}

public static class EngagementSettings
{
    public static EngagementTenantSettingsView View(EngagementTenantSettings s) =>
        new(s.ShareForTraining, s.Threshold is { } t ? (double)t : null, s.Version == 0 ? null : s.UpdatedAt, s.Version);
}

public sealed record EngagementTrainingDataView(int Rows, int Companies, int NonRenewals, int Associations, string? Csv,
    int ExcludedDemoObservations = 0, int PendingObservations = 0, string OutcomeSource = "PAID_MEMBERSHIP_TERMS_V1", int ObservationDates = 0);

/// <summary>
/// Activities before expiry, labelled exclusively by Company-Membership's mature paid terms.
/// Company keys are global across associations so a company cannot cross train/test boundaries.
/// </summary>
public static class EngagementTrainingData
{
    public const string Header = "company_key,events_attended,community_participations,b2b_posts_published,b2b_connections_made,previous_total,days_to_term_end,non_renewal,observed_on,outcome_source,event_opportunities,community_opportunities,older_total";
    public const int MaxRows = 30_000;
    public const int ObservedAfterDays = 30;
    public sealed record Row(string CompanyKey, int? EventsAttended, int? CommunityParticipations, int? B2BPostsPublished,
        int? B2BConnectionsMade, int PreviousTotal, int DaysToTermEnd, int NonRenewal, DateOnly ObservedOn, int? Events = null, int? Community = null, int? Older = null);

    private sealed record Observation(MemberEngagementFlag Flag, FlagFeatures Features, DateOnly TermEnd);

    public static bool IsDemo(MemberEngagementFlag flag) => EngagementFlagJson.Features(flag.FeaturesJson) is { } features
        && (features.DemoHistory || features.DemoDataset is not null);

    public static IReadOnlyList<Row> Build(IEnumerable<MemberEngagementFlag> flags, IEnumerable<EngagementRenewalOutcome> outcomes, DateOnly today)
    {
        var observations = flags.Where(f => !IsDemo(f)).Select(f => EngagementFlagJson.Features(f.FeaturesJson) is { DaysToTermEnd: { } left } features
                ? new Observation(f, features, f.PeriodDate.AddDays(left)) : null)
            .OfType<Observation>().ToLookup(o => (o.Flag.TenantId, o.Flag.CompanyId, o.Flag.MembershipId));
        var rows = new List<Row>();
        foreach (var outcome in outcomes.DistinctBy(o => (o.TenantId, o.SubscriptionId)).OrderBy(o => o.EndsAt))
        {
            var end = EngagementFlagRules.PeriodDate(outcome.EndsAt);
            if (today < end.AddDays(ObservedAfterDays) || outcome.NonRenewal is not (0 or 1)) continue;
            var seen = observations[(outcome.TenantId, outcome.CompanyId, outcome.MembershipId)]
                .Where(o => !o.Features.AlreadyRenewed && o.Features.DaysToTermEnd is >= 15 and <= 45
                    && Math.Abs(o.TermEnd.DayNumber - end.DayNumber) <= 2
                    && o.Flag.PeriodDate >= EngagementFlagRules.PeriodDate(outcome.StartsAt))
                .OrderBy(o => Math.Abs(o.Features.DaysToTermEnd!.Value - 30)).FirstOrDefault();
            if (seen is null) continue;
            int? Count(string code) => seen.Features.Activities.SingleOrDefault(a => a.Code == code)?.Current;
            rows.Add(new(Key(outcome.CompanyId), Count("EVENTS_ATTENDED"), Count("COMMUNITY_PARTICIPATIONS"),
                Count("B2B_POSTS_PUBLISHED"), Count("B2B_CONNECTIONS_MADE"), seen.Features.PreviousTotal, seen.Features.DaysToTermEnd!.Value,
                outcome.NonRenewal, seen.Flag.PeriodDate,
                seen.Features.Activities.SingleOrDefault(a => a.Code == "EVENTS_ATTENDED")?.Opportunities,
                seen.Features.Activities.SingleOrDefault(a => a.Code == "COMMUNITY_PARTICIPATIONS")?.Opportunities,
                seen.Features.Activities.Any(a => a.Older.HasValue) ? seen.Features.Activities.Sum(a => a.Older ?? 0) : null));
        }
        return rows.Count <= MaxRows ? rows : rows.TakeLast(MaxRows).ToArray();
    }

    private static string Key(Guid company) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"engagement-training-company-v2:{company:D}")))[..16].ToLowerInvariant();

    public static string Csv(IReadOnlyList<Row> rows)
    {
        static string N(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";
        var text = new StringBuilder(Header).Append('\n');
        foreach (var r in rows)
            text.Append(r.CompanyKey).Append(',').Append(N(r.EventsAttended)).Append(',').Append(N(r.CommunityParticipations)).Append(',')
                .Append(N(r.B2BPostsPublished)).Append(',').Append(N(r.B2BConnectionsMade)).Append(',').Append(N(r.PreviousTotal)).Append(',')
                .Append(N(r.DaysToTermEnd)).Append(',').Append(N(r.NonRenewal)).Append(',')
                .Append(r.ObservedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(",PAID_MEMBERSHIP_TERMS_V1,")
                .Append(N(r.Events)).Append(',').Append(N(r.Community)).Append(',').Append(N(r.Older)).Append('\n');
        return text.ToString();
    }
}
