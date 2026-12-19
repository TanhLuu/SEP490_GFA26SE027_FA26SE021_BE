using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement;

/// <summary>
/// "Làm mới dữ liệu" of one member: re-reads that member's activity, reclassifies it with the active model and replaces
/// its flag of the day. The other members and the association's evaluation time are left as they were.
/// The classifier is local arithmetic; no AI text is generated.
/// </summary>
public sealed class EngagementMemberRefresh(IInsightsPackagePolicy policy, IEngagementTenantMembers roster, IEngagementAssessmentFacts facts,
    IEngagementClassifier classifier, IEngagementFlagStore flags, IEngagementAlerts alerts, TimeProvider clock,
    IEngagementTenantSettingsStore? settings = null)
{
    public async Task<EngagementRefreshResult> RefreshAsync(Guid tenant, Guid company, CancellationToken ct) =>
        (await RefreshWithFactsAsync(tenant, company, false, ct)).Result;

    /// <summary>
    /// The refresh, plus the member's current facts it read (with <paramref name="financialRead"/>) so "AI phân tích" can
    /// write from them without reading the owners again. Current is null when the refresh was not due.
    /// </summary>
    public async Task<(EngagementRefreshResult Result, MemberAssessmentFacts? Current)> RefreshWithFactsAsync(Guid tenant, Guid company,
        bool financialRead, CancellationToken ct)
    {
        ReportingRules.Require(tenant != Guid.Empty && company != Guid.Empty, "INVALID_SUBJECT");
        await policy.RequireAsync(tenant, "ADVANCED_ANALYTICS", ct);
        var before = await flags.LatestForAsync(tenant, company, ct);
        var now = clock.GetUtcNow();
        if (!EngagementFlagRules.DataRefreshDue(before?.EvaluatedAt, now))
            return (new(false, before?.EvaluatedAt), null);
        var members = await roster.InTenantAsync(tenant, ct);
        var member = members.FirstOrDefault(m => m.CompanyId == company)
            ?? throw new InsightsFailure(InsightsFailureKind.NotFound, "MEMBERSHIP_NOT_FOUND");

        // The payment facts (financialRead) only feed the AI text; the classification uses the activity counts.
        var current = await facts.ReadAsync(tenant, company, financialRead, Guid.NewGuid(), ct);
        var previous = await facts.ReadAsync(tenant, company, false, Guid.NewGuid(), ct, current.WindowStart);
        var (signals, features) = EngagementSignals.From(current, previous, now);
        // One member alone has no peers: it is compared with the association's average member of the last evaluation,
        // or, for a member without one (new, or flagged before the comparison existed), with the one saved on its peers' flags.
        var association = (before is null ? null : EngagementFlagJson.Features(before.FeaturesJson)?.Association)
            ?? EngagementPeers.FromFlags((await flags.LatestAsync(tenant, members.Select(m => m.CompanyId).ToArray(), ct)).Values);
        features = features with { Association = association };
        var decision = EngagementFlagRules.Decided(signals);
        ClassifiedMember? result = null;
        var collectingOnly = false;
        if (decision is null)
        {
            var threshold = (settings is null ? null : await settings.FindAsync(tenant, ct))?.Threshold is { } own ? (double)own : (double?)null;
            try { result = (await classifier.ClassifyAsync(tenant, [signals], threshold, association, ct)).Members.FirstOrDefault(m => m.CompanyId == company); }
            catch (InsightsFailure failure) when (failure.Code == "AI_MODEL_NOT_READY") { collectingOnly = true; }
        }
        var outcome = EngagementFlagRow.Outcome(decision, result, collectingOnly, features)
            ?? throw new InsightsFailure(InsightsFailureKind.BadDependency, "AI_CONTRACT_INVALID");
        var flag = EngagementFlagRow.Create(Guid.Empty, member with { TenantId = tenant }, now, features, outcome);
        ReportingRules.Require(await flags.ReplaceMemberAsync(flag, ct), "ENGAGEMENT_NOT_EVALUATED", InsightsFailureKind.Conflict);

        if (EngagementFlagRules.NewlyNeedsAttention(before?.Classification, flag.Classification))
        {
            // The flag is already saved: a failed alert is not retried, the page still lists the member.
            try
            {
                await alerts.NotifyAsync(tenant, flag.PeriodDate, current.CompanyName is { } name ? [name] : [], 1, ct);
                await flags.MarkAlertedAsync([flag.FlagId], clock.GetUtcNow(), ct);
            }
            catch (InsightsFailure) { }
        }
        return (new(true, now), current);
    }
}
