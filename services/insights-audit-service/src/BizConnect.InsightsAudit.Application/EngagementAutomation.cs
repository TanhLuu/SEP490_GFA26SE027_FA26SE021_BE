using BizConnect.InsightsAudit.Domain;

namespace BizConnect.InsightsAudit.Application;

/// <summary>Tells the association's administrators that a member became high risk. Throws InsightsFailure when it could not.</summary>
public interface IHighRiskNotifier { Task NotifyAsync(AiRiskFact fact, Guid correlation, CancellationToken ct); }

public sealed record EngagementMember(Guid TenantId, Guid CompanyId, Guid MembershipId);
public sealed record EngagementMemberPage(IReadOnlyList<EngagementMember> Items, Guid? Next);
/// <summary>Currently active memberships of every association, keyset-paged by the owner (Company).</summary>
public interface IEngagementMemberSource { Task<EngagementMemberPage> ActiveAsync(Guid? after, int size, Guid correlation, CancellationToken ct); }

/// <summary>One analysis: score, store the projection, and deliver a pending high-risk notice when the policy asks for it.</summary>
public sealed class EngagementRiskRunner(IReportingStore store, IEngagementAnalyzer analyzer, IEngagementPolicyStore policies, IHighRiskNotifier notifier)
{
    public async Task<string> RunAsync(Guid tenant, Guid company, Guid correlation, CancellationToken ct)
    {
        var fact = await analyzer.AnalyzeAsync(tenant, company, correlation, ct);
        ReportingRules.Require(fact.TenantId == tenant && fact.CompanyId == company, "AI_SCOPE_MISMATCH", 503);
        var write = await store.ApplyRiskAsync(fact, ct);
        if (write.NotifyHighRisk && (await policies.EffectiveAsync(tenant, ct)).NotifyOnHighRisk)
        {
            try
            {
                await notifier.NotifyAsync(fact, correlation, ct);
                await store.MarkHighRiskNotifiedAsync(tenant, company, fact.SourceCalculatedAt, ct);
            }
            // The notice stays pending on the projection and is retried by the next analysis of this member.
            catch (InsightsFailure) { }
        }
        return write.Status;
    }
}

public sealed record EngagementCycleResult(int Members, int Analyzed, int Failed, bool Truncated);

/// <summary>
/// Scheduled re-analysis. Each association's own policy decides whether it runs and how often;
/// the host only bounds how much work one cycle may do.
/// </summary>
public sealed class EngagementAutomation(IEngagementMemberSource members, IEngagementPolicyStore policies, IReportingStore store,
    EngagementRiskRunner runner, TimeProvider clock)
{
    public async Task<EngagementCycleResult> RunCycleAsync(int maxAnalyses, int pageSize, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var cache = new Dictionary<Guid, EffectivePolicy>();
        int seen = 0, analyzed = 0, failed = 0;
        Guid? after = null;
        do
        {
            var correlation = Guid.NewGuid();
            var page = await members.ActiveAsync(after, pageSize, correlation, ct);
            seen += page.Items.Count;
            foreach (var group in page.Items.GroupBy(x => x.TenantId))
            {
                if (!cache.TryGetValue(group.Key, out var policy)) cache[group.Key] = policy = await policies.EffectiveAsync(group.Key, ct);
                if (!policy.AutoAnalysisEnabled || policy.Signals.Count == 0) continue;
                var companies = group.Select(x => x.CompanyId).ToArray();
                var last = await store.LastAnalyzedAsync(group.Key, companies, ct);
                foreach (var company in companies.Where(c => !last.TryGetValue(c, out var at) || at <= now.AddHours(-policy.AnalysisIntervalHours)))
                {
                    if (analyzed + failed >= maxAnalyses) return new(seen, analyzed, failed, true);
                    try { await runner.RunAsync(group.Key, company, Guid.NewGuid(), ct); analyzed++; }
                    // One unavailable owner or member must not stop the cycle; it is retried next cycle.
                    catch (InsightsFailure) { failed++; }
                }
            }
            after = page.Next;
        } while (after is not null && !ct.IsCancellationRequested);
        return new(seen, analyzed, failed, false);
    }
}
