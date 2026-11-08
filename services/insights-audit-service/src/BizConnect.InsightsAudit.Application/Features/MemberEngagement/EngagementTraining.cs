using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using BizConnect.InsightsAudit.Domain.Entities;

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
    Task<IReadOnlyList<(Guid TenantId, DateOnly Day)>> EvaluationDaysAsync(IReadOnlyList<Guid> tenants, DateOnly since, CancellationToken ct);
}

public static class EngagementSettings
{
    public static EngagementTenantSettingsView View(EngagementTenantSettings s) =>
        new(s.ShareForTraining, s.Threshold is { } t ? (double)t : null, s.Version == 0 ? null : s.UpdatedAt, s.Version);
}

public sealed record EngagementTrainingDataView(int Rows, int Companies, int NonRenewals, int Associations, string Csv);

/// <summary>
/// Labelled observations from the system's own history. For each member term that ended at least 30 days ago, the
/// observation is the classification taken 15–45 days before the term end (closest to 30, not yet renewed); the outcome
/// is "renewed" when a later classification shows the renewal or a term ending later, and "not renewed" when the
/// association was evaluated 8–30 days after the term end without the member (its membership lapsed). Undecidable
/// terms are left out. Companies are replaced by a one-way hash; nothing identifies an association or a company.
/// </summary>
public static class EngagementTrainingData
{
    public const string Header = "company_key,events_attended,community_participations,b2b_posts_published,b2b_connections_made,previous_total,days_to_term_end,non_renewal";
    public const int MaxRows = 30_000;
    public const int ObservedAfterDays = 30;
    public sealed record Row(string CompanyKey, int? EventsAttended, int? CommunityParticipations, int? B2BPostsPublished,
        int? B2BConnectionsMade, int PreviousTotal, int DaysToTermEnd, int NonRenewal);

    private sealed record Observation(MemberEngagementFlag Flag, FlagFeatures Features, DateOnly TermEnd);

    public static IReadOnlyList<Row> Build(IEnumerable<MemberEngagementFlag> flags, IEnumerable<(Guid TenantId, DateOnly Day)> evaluations, DateOnly today)
    {
        var days = evaluations.GroupBy(e => e.TenantId).ToDictionary(g => g.Key, g => g.Select(e => e.Day).ToHashSet());
        var observations = flags.Select(f => EngagementFlagJson.Features(f.FeaturesJson) is { DaysToTermEnd: { } left } features
                ? new Observation(f, features, f.PeriodDate.AddDays(left)) : null)
            .OfType<Observation>().GroupBy(o => (o.Flag.TenantId, o.Flag.CompanyId)).SelectMany(SameTerm).ToArray();
        var rows = new List<Row>();
        foreach (var company in observations.GroupBy(o => (o.Flag.TenantId, o.Flag.CompanyId)))
        {
            var history = company.OrderBy(o => o.Flag.PeriodDate).ToArray();
            foreach (var term in history.Where(o => !o.Features.AlreadyRenewed).GroupBy(o => o.TermEnd))
            {
                var end = term.Key;
                if (today < end.AddDays(ObservedAfterDays)) continue;
                var label = Outcome(history, end, days.GetValueOrDefault(company.Key.TenantId) ?? []);
                var seen = term.Where(o => o.Features.DaysToTermEnd is >= 15 and <= 45)
                    .OrderBy(o => Math.Abs(o.Features.DaysToTermEnd!.Value - 30)).FirstOrDefault();
                if (label is null || seen is null) continue;
                int? Count(string code) => seen.Features.Activities.SingleOrDefault(a => a.Code == code)?.Current;
                rows.Add(new(Key(company.Key.TenantId, company.Key.CompanyId), Count("EVENTS_ATTENDED"), Count("COMMUNITY_PARTICIPATIONS"),
                    Count("B2B_POSTS_PUBLISHED"), Count("B2B_CONNECTIONS_MADE"), seen.Features.PreviousTotal, seen.Features.DaysToTermEnd!.Value, label.Value));
            }
        }
        return rows.Count <= MaxRows ? rows : rows.TakeLast(MaxRows).ToArray();
    }

    /// <summary>Days to the term end are rounded per run, so one term can show ends a day apart; such ends are one term.</summary>
    private static IEnumerable<Observation> SameTerm(IEnumerable<Observation> company)
    {
        DateOnly? anchor = null;
        foreach (var o in company.OrderBy(o => o.TermEnd))
        {
            if (anchor is null || o.TermEnd.DayNumber - anchor.Value.DayNumber > 2) anchor = o.TermEnd;
            yield return o with { TermEnd = anchor.Value };
        }
    }

    private static int? Outcome(Observation[] history, DateOnly end, HashSet<DateOnly> evaluated)
    {
        var renewed = history.Any(o => o.Flag.PeriodDate >= end.AddDays(-60) && o.Flag.PeriodDate <= end.AddDays(ObservedAfterDays) && o.Features.AlreadyRenewed)
            || history.Any(o => o.Flag.PeriodDate > end && o.Flag.PeriodDate <= end.AddDays(ObservedAfterDays) && o.TermEnd > end.AddDays(7));
        if (renewed) return 0;
        bool After(DateOnly day) => day > end.AddDays(7) && day <= end.AddDays(ObservedAfterDays);
        var lapsed = evaluated.Any(After) && !history.Any(o => After(o.Flag.PeriodDate));
        return lapsed ? 1 : null;
    }

    private static string Key(Guid tenant, Guid company) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"engagement-training:{tenant:D}:{company:D}")))[..16].ToLowerInvariant();

    public static string Csv(IReadOnlyList<Row> rows)
    {
        static string N(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";
        var text = new StringBuilder(Header).Append('\n');
        foreach (var r in rows)
            text.Append(r.CompanyKey).Append(',').Append(N(r.EventsAttended)).Append(',').Append(N(r.CommunityParticipations)).Append(',')
                .Append(N(r.B2BPostsPublished)).Append(',').Append(N(r.B2BConnectionsMade)).Append(',').Append(N(r.PreviousTotal)).Append(',')
                .Append(N(r.DaysToTermEnd)).Append(',').Append(N(r.NonRenewal)).Append('\n');
        return text.ToString();
    }
}
