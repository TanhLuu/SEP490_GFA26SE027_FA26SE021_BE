using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.UnitTests.Common;

public sealed class FixedClock(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
}

public sealed class FakeRoster(params EngagementMember[] members) : IEngagementTenantMembers
{
    public Task<IReadOnlyList<EngagementMember>> InTenantAsync(Guid tenant, CancellationToken ct) => Task.FromResult<IReadOnlyList<EngagementMember>>(members);
}

/// <summary>Thirty-day counts per company: (events, community, posts, connections) now and in the previous window.</summary>
public sealed class FakeFacts : IEngagementAssessmentFacts
{
    public Dictionary<Guid, (int[] Now, int[] Before, bool[] Applies, DateTimeOffset? EndsAt, bool Renewed)> Members { get; } = new();
    public HashSet<Guid> Unavailable { get; } = [];
    /// <summary>Events and surveys/votes open to the member in the window (unset: not reported).</summary>
    public Dictionary<Guid, (int Events, int Community)> Offers { get; } = new();
    /// <summary>Simulated owner latency, to observe how many reads run at once.</summary>
    public TimeSpan Delay { get; set; }
    private int _reads, _running, _maxRunning;
    public int Reads => _reads;
    public int MaxConcurrentReads => _maxRunning;

    public async Task<MemberAssessmentFacts> ReadAsync(Guid tenant, Guid company, bool financialRead, Guid correlation, CancellationToken ct, DateTimeOffset? windowEnd = null)
    {
        Interlocked.Increment(ref _reads);
        var running = Interlocked.Increment(ref _running);
        int seen;
        while (running > (seen = _maxRunning) && Interlocked.CompareExchange(ref _maxRunning, running, seen) != seen) { }
        try
        {
            if (Delay > TimeSpan.Zero) await Task.Delay(Delay, ct);
            return Read(tenant, company, windowEnd);
        }
        finally { Interlocked.Decrement(ref _running); }
    }

    private MemberAssessmentFacts Read(Guid tenant, Guid company, DateTimeOffset? windowEnd)
    {
        if (Unavailable.Contains(company)) throw new InsightsFailure(InsightsFailureKind.Unavailable, "SOURCE_UNAVAILABLE");
        var (now, before, applies, endsAt, renewed) = Members[company];
        var end = windowEnd ?? TestData.T0;
        var counts = windowEnd is null ? now : before;
        decimal? Offered(int i) => Offers.TryGetValue(company, out var o) && i < 2 ? (i == 0 ? o.Events : o.Community) : null;
        var activities = MemberAssessmentContract.Codes.Select((code, i) => new MemberActivity(code, counts[i], Offered(i), applies[i] || counts[i] > 0)).ToArray();
        return new MemberAssessmentFacts(tenant, company, Guid.NewGuid(), "Công ty " + company.ToString()[..4], [], end.AddDays(-30), end,
            endsAt, renewed, null, false, null, null, activities);
    }

    public Guid Add(int[] now, int[] before, DateTimeOffset? endsAt = null, bool renewed = false, bool[]? applies = null)
    {
        var id = Guid.NewGuid();
        Members[id] = (now, before, applies ?? [true, true, true, true], endsAt, renewed);
        return id;
    }
}

/// <summary>Classifier stand-in: members with no activity in the window are classified NEEDS_ATTENTION.</summary>
public sealed class FakeClassifier : IEngagementClassifier
{
    public int Calls { get; private set; }
    public List<MemberSignals> Seen { get; } = [];
    public bool Down { get; set; }
    public static readonly EngagementModelView Model = new("renewal-test", "logistic_regression", 0.5, true, TestData.T0, 1998,
        new Dictionary<string, double> { ["auc"] = 0.72 });

    public double? Threshold { get; private set; }
    public List<AssociationAverages?> Associations { get; } = [];
    public Task<ClassificationBatch> ClassifyAsync(Guid tenant, IReadOnlyList<MemberSignals> members, double? threshold, AssociationAverages? association, CancellationToken ct)
    {
        Threshold = threshold;
        Associations.Add(association);
        if (Down) throw new InsightsFailure(InsightsFailureKind.Unavailable, "AI_CLASSIFIER_UNAVAILABLE");
        Calls++;
        Seen.AddRange(members);
        return Task.FromResult(new ClassificationBatch(Model, members.Select(m => m.CurrentTotal == 0
            ? new ClassifiedMember(m.CompanyId, EngagementClassification.NEEDS_ATTENTION, 0.81,
                [new("activity_change", "RAISES", 1.2), new("months_to_term_end", "RAISES", 0.6)])
            : new ClassifiedMember(m.CompanyId, EngagementClassification.NORMAL, 0.12, [new("events_attended", "LOWERS", -0.9)])).ToArray()));
    }
}

public sealed class FakeFlagStore : IEngagementFlagStore
{
    public List<EngagementEvaluation> Evaluations { get; } = [];
    public List<MemberEngagementFlag> Flags { get; } = [];
    public List<Guid> Alerted { get; } = [];

    public Task<IReadOnlyDictionary<Guid, MemberEngagementFlag>> LatestAsync(Guid tenant, IReadOnlyCollection<Guid> companies, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<Guid, MemberEngagementFlag>>(Flags.Where(f => f.TenantId == tenant && companies.Contains(f.CompanyId))
            .GroupBy(f => f.CompanyId).ToDictionary(g => g.Key, g => g.OrderByDescending(f => f.PeriodDate).First()));
    public Task<MemberEngagementFlag?> LatestForAsync(Guid tenant, Guid company, CancellationToken ct) =>
        Task.FromResult(Flags.Where(f => f.TenantId == tenant && f.CompanyId == company).OrderByDescending(f => f.PeriodDate).FirstOrDefault());
    public Task<EngagementEvaluation?> LastEvaluationAsync(Guid tenant, CancellationToken ct) =>
        Task.FromResult(Evaluations.Where(e => e.TenantId == tenant).OrderByDescending(e => e.PeriodDate).FirstOrDefault());
    public Task SaveAsync(EngagementEvaluation evaluation, IReadOnlyList<MemberEngagementFlag> flags, IReadOnlySet<Guid> skipped, CancellationToken ct)
    {
        Evaluations.RemoveAll(e => e.TenantId == evaluation.TenantId && e.PeriodDate == evaluation.PeriodDate);
        Flags.RemoveAll(f => f.TenantId == evaluation.TenantId && f.PeriodDate == evaluation.PeriodDate && !skipped.Contains(f.CompanyId));
        Evaluations.Add(evaluation);
        Flags.AddRange(flags);
        return Task.CompletedTask;
    }
    public Task<bool> ReplaceMemberAsync(MemberEngagementFlag flag, CancellationToken ct)
    {
        var evaluation = Evaluations.Where(e => e.TenantId == flag.TenantId).OrderByDescending(e => e.PeriodDate).FirstOrDefault();
        if (evaluation is null) return Task.FromResult(false);
        flag.EvaluationId = evaluation.EvaluationId;
        Flags.RemoveAll(f => f.TenantId == flag.TenantId && f.CompanyId == flag.CompanyId && f.PeriodDate == flag.PeriodDate);
        Flags.Add(flag);
        return Task.FromResult(true);
    }
    public Task MarkAlertedAsync(IReadOnlyList<Guid> flagIds, DateTimeOffset at, CancellationToken ct) { Alerted.AddRange(flagIds); return Task.CompletedTask; }
    public Task<IReadOnlyList<Guid>> KnownTenantsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>([TestData.Tenant]);
}

public sealed class FakeAlerts : IEngagementAlerts
{
    public List<(int Count, IReadOnlyList<string> Names)> Sent { get; } = [];
    public bool Down { get; set; }
    public Task NotifyAsync(Guid tenant, DateOnly period, IReadOnlyList<string> companyNames, int count, CancellationToken ct)
    {
        if (Down) throw new InsightsFailure(InsightsFailureKind.Unavailable, "NOTIFICATION_UNAVAILABLE");
        Sent.Add((count, companyNames));
        return Task.CompletedTask;
    }
}
