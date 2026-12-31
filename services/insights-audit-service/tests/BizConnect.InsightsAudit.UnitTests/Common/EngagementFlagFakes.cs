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

/// <summary>
/// Thirty-day counts per company: (events, community, posts, connections) now and in every earlier window.
/// The membership id equals the company id, so a stored flag can be matched to the facts.
/// </summary>
public sealed class FakeFacts : IEngagementAssessmentFacts
{
    private readonly object _gate = new();
    public Dictionary<Guid, (int[] Now, int[] Before, bool[] Applies, DateTimeOffset? EndsAt, bool Renewed)> Members { get; } = new();
    public Dictionary<Guid, DateTimeOffset> Joined { get; } = new();
    public HashSet<Guid> Unavailable { get; } = [];
    public List<bool> FinancialReads { get; } = [];
    /// <summary>Simulated owner latency, to observe how many reads run at once.</summary>
    public TimeSpan Delay { get; set; }
    private int _reads, _running, _maxRunning;
    public int Reads => _reads;
    public int MaxConcurrentReads => _maxRunning;

    public async Task<MemberAssessmentFacts> ReadAsync(Guid tenant, Guid company, bool financialRead, Guid correlation, CancellationToken ct, DateTimeOffset? windowEnd = null)
    {
        Interlocked.Increment(ref _reads);
        lock (_gate) FinancialReads.Add(financialRead);
        var running = Interlocked.Increment(ref _running);
        int seen;
        while (running > (seen = _maxRunning) && Interlocked.CompareExchange(ref _maxRunning, running, seen) != seen) { }
        try
        {
            if (Delay > TimeSpan.Zero) await Task.Delay(Delay, ct);
            return Read(tenant, company, financialRead, windowEnd);
        }
        finally { Interlocked.Decrement(ref _running); }
    }

    private MemberAssessmentFacts Read(Guid tenant, Guid company, bool financialRead, DateTimeOffset? windowEnd)
    {
        if (Unavailable.Contains(company)) throw new InsightsFailure(InsightsFailureKind.Unavailable, "SOURCE_UNAVAILABLE");
        var (now, before, applies, endsAt, renewed) = Members[company];
        var end = windowEnd ?? TestData.T0;
        var counts = windowEnd is null ? now : before;
        var activities = MemberAssessmentContract.Codes.Select((code, i) => new MemberActivity(code, counts[i], null, applies[i] || counts[i] > 0)).ToArray();
        DateTimeOffset? joined = Joined.TryGetValue(company, out var at) ? at : null;
        return new MemberAssessmentFacts(tenant, company, company, "Công ty " + company.ToString()[..4], [], end.AddDays(-30), end,
            endsAt, renewed, null, financialRead, financialRead ? 0 : null, null, activities, JoinedAt: joined);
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
    public static readonly EngagementModelView Model = new("renewal-test", 0.5, true, TestData.T0, 1998,
        new Dictionary<string, double> { ["auc"] = 0.72 });

    public Task<ClassificationBatch> ClassifyAsync(Guid tenant, IReadOnlyList<MemberSignals> members, CancellationToken ct)
    {
        if (Down) throw new InsightsFailure(InsightsFailureKind.Unavailable, "AI_CLASSIFIER_UNAVAILABLE");
        Calls++;
        Seen.AddRange(members);
        return Task.FromResult(new ClassificationBatch(Model, members.Select(m => m.CurrentTotal == 0
            ? new ClassifiedMember(m.CompanyId, EngagementClassification.NEEDS_ATTENTION, 0.81,
                [new("activity_change", "RAISES", 1.2), new("months_to_term_end", "RAISES", 0.6)])
            : new ClassifiedMember(m.CompanyId, EngagementClassification.NORMAL, 0.12, [new("events_attended", "LOWERS", -0.9)])).ToArray()));
    }
}

/// <summary>Flags and evaluations in memory with the same replace and preserve rules as the real store.</summary>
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

/// <summary>What the member can still join, as Community-Event would answer.</summary>
public sealed class FakeOpenActivities(params OpenActivity[] items) : IMemberOpenActivities
{
    public Task<IReadOnlyList<OpenActivity>> ReadAsync(Guid tenant, Guid company, Guid membership, Guid correlation, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<OpenActivity>>(items);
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

/// <summary>The platform's single schedule row, in memory.</summary>
public sealed class FakeScheduleStore : IEngagementScheduleStore
{
    public EngagementScheduleSettings Row { get; } = new() { Enabled = true, IntervalHours = 24, RunAtHour = 2, Version = 1 };
    public int Saves { get; private set; }
    public Task<EngagementScheduleSettings> GetAsync(CancellationToken ct) => Task.FromResult(Row);
    public Task SaveAsync(EngagementScheduleSettings settings, CancellationToken ct) { Saves++; return Task.CompletedTask; }
    public Task MarkRunAsync(DateTimeOffset at, CancellationToken ct) { Row.LastRunAt = at; return Task.CompletedTask; }
}

public sealed class FakeRiskStore : IEngagementRiskStore
{
    public (Guid Tenant, int Page, int Size, IReadOnlyList<EngagementMember> Roster, EngagementQuery? Query)? Last { get; private set; }
    public Task<EngagementDashboardPage> RisksAsync(Guid tenant, int page, int size, IReadOnlyList<EngagementMember> roster, CancellationToken ct,
        EngagementQuery? query = null)
    {
        Last = (tenant, page, size, roster, query);
        return Task.FromResult(new EngagementDashboardPage([], page, size, roster.Count, TestData.T0));
    }
}

/// <summary>AI analysis jobs visible only to the account that requested them; records how each job was settled.</summary>
public sealed class FakeNarrativeJobs : IEngagementNarrativeJobs
{
    private readonly Dictionary<Guid, (EngagementNarrativeJobView View, Guid Owner)> _views = new();
    /// <summary>Status the store answers a queue request with (RUNNING when the same request was already picked up).</summary>
    public EngagementJobStatus QueueStatus { get; set; } = EngagementJobStatus.QUEUED;
    public List<(Guid Company, Guid Actor, Guid RequestId, EngagementNarrativePreparation? Preparation)> Queued { get; } = [];
    public EngagementNarrativePreparation? Prepared => Queued.Count == 0 ? null : Queued[^1].Preparation;
    /// <summary>False when the worker's lease was lost before the prepared facts were stored.</summary>
    public bool PrepareAccepted { get; set; } = true;
    public int PrepareCalls { get; private set; }
    /// <summary>False when a busy job has waited longer than allowed.</summary>
    public bool DeferAccepted { get; set; } = true;
    public int Deferrals { get; private set; }
    public (EngagementNarrativeView? Result, string? Error)? Completed { get; private set; }

    public EngagementNarrativeJobView Add(Guid owner, EngagementJobStatus status, bool financial = false)
    {
        var view = new EngagementNarrativeJobView(Guid.NewGuid(), TestData.Tenant, Guid.NewGuid(), status, TestData.T0, null, null, 0, null, null, financial);
        _views[view.JobId] = (view, owner);
        return view;
    }

    public Task<EngagementNarrativeJobView> QueueAsync(Guid tenant, Guid company, Guid actor, Guid requestId, CancellationToken ct, EngagementNarrativePreparation? preparation = null)
    {
        Queued.Add((company, actor, requestId, preparation));
        return Task.FromResult(new EngagementNarrativeJobView(Guid.NewGuid(), tenant, company, QueueStatus, TestData.T0, null, null, 0, null, null));
    }
    public Task<EngagementNarrativeJobView?> GetAsync(Guid tenant, Guid actor, Guid jobId, CancellationToken ct) =>
        Task.FromResult(_views.TryGetValue(jobId, out var row) && row.Owner == actor && row.View.TenantId == tenant ? row.View : null);
    public Task<EngagementNarrativeJob?> ClaimAsync(Guid leaseToken, CancellationToken ct) => Task.FromResult<EngagementNarrativeJob?>(null);
    public Task<bool> RenewAsync(Guid jobId, Guid leaseToken, CancellationToken ct) => Task.FromResult(true);
    public Task<bool> PrepareAsync(Guid jobId, Guid leaseToken, EngagementNarrativePreparation preparation, CancellationToken ct) { PrepareCalls++; return Task.FromResult(PrepareAccepted); }
    public Task CompleteAsync(Guid jobId, Guid leaseToken, EngagementNarrativeView? result, string? error, CancellationToken ct) { Completed = (result, error); return Task.CompletedTask; }
    public Task<bool> DeferAsync(Guid jobId, Guid leaseToken, TimeSpan delay, TimeSpan maxWait, CancellationToken ct) { Deferrals++; return Task.FromResult(DeferAccepted); }
}

/// <summary>AI narrative provider; can fail with a chosen error.</summary>
public sealed class FakeNarrative : IEngagementNarrative
{
    public Exception? Failure { get; set; }
    public int PrepareCalls { get; private set; }
    public int AnalyzeCalls { get; private set; }

    public Task<EngagementNarrativePreparation> PrepareAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct)
    {
        PrepareCalls++;
        return Task.FromResult(new EngagementNarrativePreparation("{}", "v1", "LOW"));
    }
    public Task<EngagementNarrativeView> AnalyzePreparedAsync(Guid tenant, Guid company, Guid requestId, EngagementNarrativePreparation preparation, CancellationToken ct)
    {
        AnalyzeCalls++;
        return Failure is not null ? throw Failure : Task.FromResult(new EngagementNarrativeView(Guid.NewGuid(), "LOW", "Hoạt động thấp trong 30 ngày.", false));
    }
}
