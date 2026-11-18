using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.UnitTests.Common;

public static class TestData
{
    public static readonly DateTimeOffset T0 = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
    public static readonly Guid Tenant = Guid.NewGuid();
    public static PeriodFilter Month => new(T0, T0.AddDays(30));
    public static AuditFilter AuditMonth => new(T0, T0.AddDays(30));
}

/// <summary>The signed-in caller. Association admin of <see cref="TestData.Tenant"/> with report, export and audit rights by default.</summary>
public sealed class TestActor : ICurrentActor
{
    public Guid? AccountId { get; set; } = Guid.NewGuid();
    public Guid? TenantId { get; set; } = TestData.Tenant;
    public string? Role { get; set; } = "ASSOCIATION_ADMIN";
    public IReadOnlySet<string> Permissions { get; set; } =
        new HashSet<string> { "INSIGHTS_REPORT_READ", "INSIGHTS_EXPORT", "INSIGHTS_AUDIT_READ" };

    public static TestActor SuperAdmin() => new() { Role = "SUPER_ADMIN", TenantId = null };
    public TestActor With(params string[] permissions) { Permissions = Permissions.Concat(permissions).ToHashSet(); return this; }
}

/// <summary>Association package check; can be told that a capability is not in the package.</summary>
public sealed class FakePackagePolicy : IInsightsPackagePolicy
{
    public string? Disabled { get; set; }
    public List<string> Checked { get; } = [];

    public Task RequireAsync(Guid tenant, string code, CancellationToken ct)
    {
        Checked.Add(code);
        return code == Disabled ? throw new InsightsFailure(InsightsFailureKind.Forbidden, "PACKAGE_CAPABILITY_DISABLED") : Task.CompletedTask;
    }
}

public sealed class FakeAuditStore : IAuditStore
{
    public List<AuditEvent> Events { get; } = [];
    public List<string> Privileged { get; } = [];

    public Task<PageResult<AuditEvent>> SearchAsync(Guid? tenant, AuditFilter filter, CancellationToken ct)
    {
        var rows = Events.Where(e => tenant is null || e.TenantId == tenant).ToArray();
        return Task.FromResult(new PageResult<AuditEvent>(rows, filter.Page, filter.Size, rows.Length));
    }

    public Task PrivilegedAsync(Guid actor, Guid? tenant, string action, Guid? resource, Guid? correlation, CancellationToken ct)
    { Privileged.Add(action); return Task.CompletedTask; }

    public Task<bool> IngestAsync(OwnerEvidence evidence, CancellationToken ct) => Task.FromResult(true);
    public Task<int> IngestBatchAsync(IReadOnlyList<OwnerEvidence> evidence, CancellationToken ct) => Task.FromResult(evidence.Count);
}

public sealed class FakeAuditRefresh : IAuditRefresh
{
    public int Calls { get; private set; }
    public Task<AuditSynchronization> RefreshAsync(Guid? tenant, CancellationToken ct) { Calls++; return Task.FromResult(new AuditSynchronization("SYNCHRONIZED", TestData.T0)); }
}

public sealed class FakeReportStore : IReportStore
{
    public bool HasData { get; set; } = true;

    public Task<ReportResult> ReportAsync(Guid tenant, string code, PeriodFilter period, CancellationToken ct)
    {
        var rows = HasData ? new[] { new MetricRow("MEMBERSHIP_ACTIVE", "COUNT", "CURRENT_STATE_AT_CAPTURE", MetricDimensionType.NONE, null, null, 12, period.Start, period.End, period.End) } : [];
        return Task.FromResult(new ReportResult(code, tenant, period, rows, [], HasData ? "OBSERVED_DATA" : "NO_DATA"));
    }

    public Task CaptureAsync(OwnerMetric metric, CancellationToken ct) => Task.CompletedTask;
}

/// <summary>Export jobs by id; Kind is the report family, or AUDIT.</summary>
public sealed class FakeExportStore : IExportStore
{
    public Dictionary<Guid, ExportStatus> Jobs { get; } = new();
    public int Queued { get; private set; }

    public ExportStatus Add(string kind, ExportJobStatus status = ExportJobStatus.READY)
    {
        var job = new ExportStatus(Guid.NewGuid(), kind, status, "XLSX", TestData.T0, TestData.T0, TestData.T0.AddDays(7), "sha256");
        Jobs[job.Id] = job;
        return job;
    }

    public Task<ExportStatus> QueueAsync(Guid? tenant, Guid actor, ExportInput? report, AuditFilter? audit, CancellationToken ct, Guid? correlation = null, int capacity = 10)
    {
        Queued++;
        return Task.FromResult(Add(report?.ReportCode ?? "AUDIT", ExportJobStatus.QUEUED));
    }

    public Task<ExportStatus?> StatusAsync(Guid id, bool audit, Guid? tenant, Guid actor, CancellationToken ct) => Task.FromResult(Jobs.GetValueOrDefault(id));

    public Task<ExportDownload> DownloadAsync(Guid id, bool audit, Guid? tenant, Guid actor, CancellationToken ct) =>
        Task.FromResult(new ExportDownload([1, 2, 3], "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "report.xlsx", "sha256"));


    public (Guid? Tenant, Guid Actor, int Limit)? Listed { get; private set; }

    public Task<IReadOnlyList<ExportStatus>> ListAsync(Guid? tenant, Guid actor, int limit, CancellationToken ct)
    {
        Listed = (tenant, actor, limit);
        return Task.FromResult<IReadOnlyList<ExportStatus>>(Jobs.Values.OrderByDescending(x => x.RequestedAt).ToList());
    }
}

public sealed class FakeMembers : IEngagementTenantMembers
{
    public IReadOnlyList<EngagementMember> Members { get; } = [new(TestData.Tenant, Guid.NewGuid(), Guid.NewGuid())];
    public Task<IReadOnlyList<EngagementMember>> InTenantAsync(Guid tenant, CancellationToken ct) => Task.FromResult(Members);
}

public sealed class FakeRiskStore : IEngagementRiskStore
{
    public IReadOnlyList<EngagementMember>? Roster { get; private set; }
    public Task<EngagementDashboardPage> RisksAsync(Guid tenant, int page, int size, IReadOnlyList<EngagementMember> roster, CancellationToken ct,
        EngagementQuery? query = null)
    {
        Roster = roster;
        return Task.FromResult(new EngagementDashboardPage([], page, size, 0, TestData.T0));
    }
}

/// <summary>AI analysis jobs; records how each job was settled.</summary>
public sealed class FakeNarrativeJobs : IEngagementNarrativeJobs
{
    public Dictionary<Guid, EngagementNarrativeJobView> Views { get; } = new();
    public (EngagementNarrativeView? Result, string? Error)? Completed { get; private set; }
    public bool Deferred { get; private set; }

    public EngagementNarrativeJobView Add(EngagementJobStatus status, bool financial = false)
    {
        var view = new EngagementNarrativeJobView(Guid.NewGuid(), TestData.Tenant, Guid.NewGuid(), status, TestData.T0, null, null, 0, null, null, financial);
        Views[view.JobId] = view;
        return view;
    }

    public EngagementNarrativePreparation? Prepared { get; private set; }
    public Task<EngagementNarrativeJobView> QueueAsync(Guid tenant, Guid company, Guid actor, Guid requestId, CancellationToken ct, EngagementNarrativePreparation? preparation = null)
    {
        Prepared = preparation;
        return Task.FromResult(Add(EngagementJobStatus.QUEUED));
    }
    public Task<EngagementNarrativeJobView?> GetAsync(Guid tenant, Guid actor, Guid jobId, CancellationToken ct) => Task.FromResult(Views.GetValueOrDefault(jobId));
    public Task<EngagementNarrativeJob?> ClaimAsync(Guid leaseToken, CancellationToken ct) => Task.FromResult<EngagementNarrativeJob?>(null);
    public Task<bool> RenewAsync(Guid jobId, Guid leaseToken, CancellationToken ct) => Task.FromResult(true);
    public Task<bool> PrepareAsync(Guid jobId, Guid leaseToken, EngagementNarrativePreparation preparation, CancellationToken ct) => Task.FromResult(true);
    public Task CompleteAsync(Guid jobId, Guid leaseToken, EngagementNarrativeView? result, string? error, CancellationToken ct) { Completed = (result, error); return Task.CompletedTask; }
    public Task<bool> DeferAsync(Guid jobId, Guid leaseToken, TimeSpan delay, TimeSpan maxWait, CancellationToken ct) { Deferred = true; return Task.FromResult(true); }
}

/// <summary>AI narrative provider; can fail with a chosen error.</summary>
public sealed class FakeNarrative : IEngagementNarrative
{
    public Exception? Failure { get; set; }

    public Task<EngagementNarrativeView> AnalyzeAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct) => throw new NotSupportedException();
    public Task<EngagementNarrativePreparation> PrepareAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct) =>
        Task.FromResult(new EngagementNarrativePreparation("{}", "v1", "LOW"));
    public Task<EngagementNarrativeView> AnalyzePreparedAsync(Guid tenant, Guid company, Guid requestId, EngagementNarrativePreparation preparation, CancellationToken ct) =>
        Failure is not null ? throw Failure : Task.FromResult(new EngagementNarrativeView(Guid.NewGuid(), "LOW", "Hoạt động thấp trong 30 ngày.", false));
}
