using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Application.Behaviors;
using BizConnect.InsightsAudit.Application.Features.Audit.Queries.SearchAudit;
using BizConnect.InsightsAudit.Application.Features.Exports.Commands.QueueExport;
using BizConnect.InsightsAudit.Application.Features.Exports.Queries.DownloadExport;
using BizConnect.InsightsAudit.Application.Features.Exports.Queries.GetExport;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.QueueEngagementNarrative;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RunEngagementNarrativeJob;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementNarrativeJob;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementRisks;
using BizConnect.InsightsAudit.Application.Features.Reports.Queries.GetReport;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests;

/// <summary>FN-058 member engagement, FN-059 reports and exports, FN-060 activity log.</summary>
public sealed partial class InsightsTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 31, 3, 0, 0, TimeSpan.Zero);
    private static readonly PeriodFilter October = new(new(2026, 10, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Store _store = new();

    private sealed class Actor : ICurrentActor
    {
        public Guid? AccountId { get; init; } = Guid.NewGuid();
        public Guid? TenantId { get; init; }
        public string? Role { get; init; }
        public IReadOnlySet<string> Permissions { get; init; } = new HashSet<string>();
    }
    private const string Read = "INSIGHTS_REPORT_READ", Finance = "INSIGHTS_FINANCIAL_READ", Audit = "INSIGHTS_AUDIT_READ", Export = "INSIGHTS_EXPORT";
    private Actor Admin(params string[] permissions) => new() { TenantId = _tenant, Role = "ASSOCIATION_ADMIN", Permissions = permissions.ToHashSet() };
    private static Actor SuperAdmin(params string[] permissions) => new() { Role = "SUPER_ADMIN", Permissions = permissions.ToHashSet() };

    private sealed class Store : IAuditStore, IReportStore, IExportStore, IEngagementRiskStore
    {
        public readonly List<AuditEvent> Events = new();
        public readonly List<string> Privileged = new();
        public readonly Dictionary<Guid, ExportStatus> Exports = new();
        public bool ObservedData = true;
        public IReadOnlyList<EngagementMember>? Roster;
        public int Queued;
        public Task<PageResult<AuditEvent>> SearchAsync(Guid? tenant, AuditFilter filter, CancellationToken ct)
        {
            var rows = Events.Where(e => tenant is null || e.TenantId == tenant).ToList();
            return Task.FromResult(new PageResult<AuditEvent>(rows, filter.Page, filter.Size, rows.Count));
        }
        public Task<ReportResult> ReportAsync(Guid tenant, string code, PeriodFilter period, CancellationToken ct)
        {
            var rows = ObservedData ? new[] { new MetricRow("MEMBERSHIP_ACTIVE", "COUNT", "CURRENT_STATE_AT_CAPTURE", MetricDimensionType.NONE, null, null, 42, period.Start, period.End, T0) } : [];
            return Task.FromResult(new ReportResult(code, tenant, period, rows, [], ObservedData ? "OBSERVED_DATA" : "NO_DATA"));
        }
        public Task<EngagementDashboardPage> RisksAsync(Guid tenant, int page, int size, CancellationToken ct, IReadOnlyList<EngagementMember>? roster = null)
        {
            Roster = roster;
            var rows = (roster ?? []).Select(m => new EngagementDashboardRow(m.CompanyId, m.MembershipId, "ABC Corp", [], null, [], null, null, true)).ToList();
            return Task.FromResult(new EngagementDashboardPage(rows, page, size, rows.Count, T0));
        }
        public Task<ExportStatus> QueueAsync(Guid? tenant, Guid actor, ExportInput? report, AuditFilter? audit, CancellationToken ct, Guid? correlation = null)
        {
            Queued++;
            var status = new ExportStatus(Guid.NewGuid(), report?.ReportCode ?? "AUDIT", ExportJobStatus.QUEUED, report?.Format ?? "CSV", T0, null, null, null);
            Exports[status.Id] = status;
            return Task.FromResult(status);
        }
        public Task<ExportStatus?> StatusAsync(Guid id, bool audit, Guid? tenant, Guid actor, CancellationToken ct) => Task.FromResult(Exports.GetValueOrDefault(id));
        public Task<ExportDownload> DownloadAsync(Guid id, bool audit, Guid? tenant, Guid actor, CancellationToken ct) =>
            Task.FromResult(new ExportDownload("code,value\nMEMBERSHIP_ACTIVE,42\n"u8.ToArray(), "text/csv", "report.csv", "abc123"));
        public Task PrivilegedAsync(Guid actor, Guid? tenant, string action, Guid? resource, Guid? correlation, CancellationToken ct) { Privileged.Add(action); return Task.CompletedTask; }
        public Task<bool> IngestAsync(OwnerEvidence evidence, CancellationToken ct) => throw new NotSupportedException();
        public Task CaptureAsync(OwnerMetric metric, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> ProcessExportsAsync(CancellationToken ct) => throw new NotSupportedException();
        public ExportStatus Ready(string kind)
        {
            var status = new ExportStatus(Guid.NewGuid(), kind, ExportJobStatus.READY, "CSV", T0.AddMinutes(-5), T0, T0.AddDays(1), "abc123");
            Exports[status.Id] = status;
            return status;
        }
    }

    private sealed class Members(params EngagementMember[] rows) : IEngagementTenantMembers
    {
        public Task<IReadOnlyList<EngagementMember>> InTenantAsync(Guid tenant, CancellationToken ct) => Task.FromResult<IReadOnlyList<EngagementMember>>(rows);
    }
    private sealed class Refresh : IAuditRefresh
    {
        public int Calls;
        public Task<AuditSynchronization> RefreshAsync(Guid? tenant, CancellationToken ct) { Calls++; return Task.FromResult(new AuditSynchronization("SYNCHRONIZED", T0)); }
    }
    private sealed class Package(bool enabled = true) : IInsightsPackagePolicy
    {
        public Task RequireAsync(Guid tenant, string code, CancellationToken ct) => enabled ? Task.CompletedTask : throw new InsightsFailure(403, "PACKAGE_CAPABILITY_DISABLED");
    }

    /// <summary>Sends each reporting request to its MediatR handler, as the controllers do.</summary>
    private sealed class ReportHandlers(Actor actor, Store store, Refresh? refresh, Members? members)
    {
        public Task<PageResult<AuditEvent>> Handle(SearchAuditQuery request, CancellationToken ct) => new SearchAuditQueryHandler(actor, store, refresh).Handle(request, ct);
        public Task<ReportResult> Handle(GetReportQuery request, CancellationToken ct) => new GetReportQueryHandler(actor, store).Handle(request, ct);
        public Task<EngagementDashboardPage> Handle(GetEngagementRisksQuery request, CancellationToken ct) => new GetEngagementRisksQueryHandler(actor, store, members).Handle(request, ct);
        public Task<ExportStatus> Handle(QueueExportCommand request, CancellationToken ct) => new QueueExportCommandHandler(actor, store, store).Handle(request, ct);
        public Task<ExportStatus> Handle(GetExportQuery request, CancellationToken ct) => new GetExportQueryHandler(actor, store).Handle(request, ct);
        public Task<ExportDownload> Handle(DownloadExportQuery request, CancellationToken ct) => new DownloadExportQueryHandler(actor, store).Handle(request, ct);
    }
    private ReportHandlers Reports(Actor actor, Refresh? refresh = null, Members? members = null) => new(actor, _store, refresh, members);

    private sealed class NarrativeJobHandlers(Actor actor, IEngagementNarrativeJobs jobs, IInsightsPackagePolicy policy, EngagementNarrativeWakeup? wakeup = null)
    {
        public Task<EngagementNarrativeJobView> Handle(QueueEngagementNarrativeCommand request, CancellationToken ct) =>
            new QueueEngagementNarrativeCommandHandler(actor, jobs, policy, wakeup).Handle(request, ct);
        public Task<EngagementNarrativeJobView> Handle(GetEngagementNarrativeJobQuery request, CancellationToken ct) =>
            new GetEngagementNarrativeJobQueryHandler(actor, jobs, policy).Handle(request, ct);
    }
    private sealed class NarrativeRunner(IEngagementNarrativeJobs jobs, IInsightsPackagePolicy policy, IEngagementNarrative narrative)
    {
        public Task RunAsync(EngagementNarrativeJob job, Guid leaseToken, CancellationToken ct) =>
            new RunEngagementNarrativeJobCommandHandler(jobs, policy, narrative).Handle(new(job, leaseToken), ct);
    }
    private static async Task<InsightsFailure> Fails(Func<Task> action) => await Assert.ThrowsAsync<InsightsFailure>(action);

    // FN-058-01 View member engagement
    [Fact, UnitCase("FN-058-01", "UTCID01", "N", Pre = "Association admin of T1 with INSIGHTS_REPORT_READ; roster of 2 members", Input = "page 1, size 20",
        Return = "2 member rows; roster passed to store")]
    public async Task FN058_01_UTCID01_Dashboard()
    {
        var members = new Members(new(_tenant, Guid.NewGuid(), Guid.NewGuid()), new(_tenant, Guid.NewGuid(), Guid.NewGuid()));
        var page = await Reports(Admin(Read), members: members).Handle(new GetEngagementRisksQuery(_tenant, 1, 20), default);
        Assert.Equal(2, page.Items.Count);
        Assert.Equal(2, _store.Roster!.Count);
    }

    [Fact, UnitCase("FN-058-01", "UTCID02", "A", Pre = "Super admin with INSIGHTS_REPORT_READ", Input = "open member care page of T1",
        Return = "No data", Exception = "InsightsFailure 403 FORBIDDEN")]
    public async Task FN058_01_UTCID02_SuperAdmin()
        => Assert.Equal(403, (await Fails(() => Reports(SuperAdmin(Read)).Handle(new GetEngagementRisksQuery(_tenant, 1, 20), default))).Status);

    [Fact, UnitCase("FN-058-01", "UTCID03", "A", Pre = "Association admin of T2", Input = "open member care page of T1",
        Return = "No data", Exception = "InsightsFailure 403 FORBIDDEN")]
    public async Task FN058_01_UTCID03_OtherTenant()
        => Assert.Equal("FORBIDDEN", (await Fails(() => Reports(new Actor { TenantId = Guid.NewGuid(), Role = "ASSOCIATION_ADMIN", Permissions = new HashSet<string> { Read } })
            .Handle(new GetEngagementRisksQuery(_tenant, 1, 20), default))).Code);

    [Fact, UnitCase("FN-058-01", "UTCID04", "B", Pre = "Association admin of T1", Input = "size = 101",
        Return = "No data", Exception = "InsightsFailure 400 INVALID_FILTER")]
    public async Task FN058_01_UTCID04_Size101()
        => Assert.Equal("INVALID_FILTER", (await Fails(() => Reports(Admin(Read)).Handle(new GetEngagementRisksQuery(_tenant, 1, 101), default))).Code);

    [Fact, UnitCase("FN-058-01", "UTCID05", "A", Pre = "Tenant package lacks ADVANCED_ANALYTICS", Input = "open member care page through pipeline",
        Return = "Handler not reached", Exception = "InsightsFailure 403 PACKAGE_CAPABILITY_DISABLED")]
    public async Task FN058_01_UTCID05_PackageDisabled()
    {
        var reached = false;
        var behavior = new InsightsPackageBehavior<GetEngagementRisksQuery, EngagementDashboardPage>(Admin(Read), new Package(false));
        Assert.Equal("PACKAGE_CAPABILITY_DISABLED", (await Fails(() => behavior.Handle(new GetEngagementRisksQuery(_tenant, 1, 20), _ => { reached = true; return Task.FromResult<EngagementDashboardPage>(null!); }, default))).Code);
        Assert.False(reached);
    }

    [Fact, UnitCase("FN-058-01", "UTCID06", "N", Pre = "Member projection with context JSON (company ABC Corp, industry Logistics)", Input = "build dashboard row",
        Return = "Row shows ABC Corp and Logistics; can request explanation")]
    public void FN058_01_UTCID06_Row()
    {
        var row = EngagementDashboard.Row(new EngagementRiskProjection { TenantId = _tenant, CompanyId = Guid.NewGuid(), MembershipId = Guid.NewGuid(),
            ContextJson = "{\"companyName\":\"ABC Corp\",\"industries\":[\"Logistics\"],\"capturedAt\":\"2026-10-31T03:00:00Z\"}" });
        Assert.Equal("ABC Corp", row.CompanyName);
        Assert.Equal(["Logistics"], row.Industries);
        Assert.True(row.CanExplain);
    }

    // FN-058-02 Request AI analysis and view result
    private sealed class Jobs : IEngagementNarrativeJobs
    {
        public EngagementNarrativeJobView? Stored;
        public string? Error; public bool Deferred; public bool Busy = true;
        public Task<EngagementNarrativeJobView> QueueAsync(Guid tenant, Guid company, Guid actor, Guid requestId, CancellationToken ct, EngagementNarrativePreparation? preparation = null)
            => Task.FromResult(Stored = new EngagementNarrativeJobView(Guid.NewGuid(), tenant, company, EngagementJobStatus.QUEUED, T0, null, null, 5, null, null));
        public Task<EngagementNarrativeJobView?> GetAsync(Guid tenant, Guid actor, Guid jobId, CancellationToken ct) => Task.FromResult(Stored?.JobId == jobId ? Stored : null);
        public Task<EngagementNarrativeJob?> ClaimAsync(Guid leaseToken, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> RenewAsync(Guid jobId, Guid leaseToken, CancellationToken ct) => Task.FromResult(true);
        public Task<bool> PrepareAsync(Guid jobId, Guid leaseToken, EngagementNarrativePreparation preparation, CancellationToken ct) => Task.FromResult(true);
        public Task CompleteAsync(Guid jobId, Guid leaseToken, EngagementNarrativeView? result, string? error, CancellationToken ct) { Error = error; return Task.CompletedTask; }
        public Task<bool> DeferAsync(Guid jobId, Guid leaseToken, TimeSpan delay, TimeSpan maxWait, CancellationToken ct) { Deferred = true; return Task.FromResult(Busy); }
    }
    private sealed class Narrative(Exception failure) : IEngagementNarrative
    {
        public Task<EngagementNarrativeView> AnalyzeAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct) => throw failure;
        public Task<EngagementNarrativePreparation> PrepareAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct) => Task.FromResult(new EngagementNarrativePreparation("{}", "v", "UNKNOWN"));
        public Task<EngagementNarrativeView> AnalyzePreparedAsync(Guid tenant, Guid company, Guid requestId, EngagementNarrativePreparation preparation, CancellationToken ct) => throw failure;
    }

    [Fact, UnitCase("FN-058-02", "UTCID01", "N", Pre = "Association admin of T1 with INSIGHTS_REPORT_READ", Input = "queue analysis for company C1 (new request id)",
        Return = "Job QUEUED; idle worker woken")]
    public async Task FN058_02_UTCID01_Queue()
    {
        var wakeup = new EngagementNarrativeWakeup();
        var next = wakeup.Next;
        var job = await new NarrativeJobHandlers(Admin(Read), new Jobs(), new Package(), wakeup).Handle(new QueueEngagementNarrativeCommand(_tenant, Guid.NewGuid(), Guid.NewGuid()), default);
        Assert.Equal(EngagementJobStatus.QUEUED, job.Status);
        Assert.True(next.IsCompleted);
    }

    [Fact, UnitCase("FN-058-02", "UTCID02", "A", Pre = "Association admin of T1", Input = "companyId = Guid.Empty",
        Return = "No job", Exception = "InsightsFailure 400 INVALID_SUBJECT")]
    public async Task FN058_02_UTCID02_EmptyCompany()
        => Assert.Equal("INVALID_SUBJECT", (await Fails(() => new NarrativeJobHandlers(Admin(Read), new Jobs(), new Package()).Handle(new QueueEngagementNarrativeCommand(_tenant, Guid.Empty, Guid.NewGuid()), default))).Code);

    [Fact, UnitCase("FN-058-02", "UTCID03", "N", Pre = "Job J1 SUCCEEDED; package still includes ADVANCED_ANALYTICS", Input = "get job J1",
        Return = "Job J1 with status SUCCEEDED")]
    public async Task FN058_02_UTCID03_GetResult()
    {
        var jobs = new Jobs { Stored = new(Guid.NewGuid(), _tenant, Guid.NewGuid(), EngagementJobStatus.SUCCEEDED, T0.AddMinutes(-2), T0.AddMinutes(-1), T0, 0, null, null) };
        Assert.Equal(EngagementJobStatus.SUCCEEDED, (await new NarrativeJobHandlers(Admin(Read), jobs, new Package()).Handle(new GetEngagementNarrativeJobQuery(_tenant, jobs.Stored.JobId), default)).Status);
    }

    [Fact, UnitCase("FN-058-02", "UTCID04", "A", Pre = "Job id unknown", Input = "get job",
        Return = "No data", Exception = "InsightsFailure 404 AI_ANALYSIS_JOB_NOT_FOUND")]
    public async Task FN058_02_UTCID04_NotFound()
        => Assert.Equal("AI_ANALYSIS_JOB_NOT_FOUND", (await Fails(() => new NarrativeJobHandlers(Admin(Read), new Jobs(), new Package()).Handle(new GetEngagementNarrativeJobQuery(_tenant, Guid.NewGuid()), default))).Code);

    [Fact, UnitCase("FN-058-02", "UTCID05", "A", Pre = "Job result used financial data; actor lacks INSIGHTS_FINANCIAL_READ", Input = "get job",
        Return = "Result hidden", Exception = "InsightsFailure 403 FORBIDDEN")]
    public async Task FN058_02_UTCID05_FinancialResult()
    {
        var jobs = new Jobs { Stored = new(Guid.NewGuid(), _tenant, Guid.NewGuid(), EngagementJobStatus.SUCCEEDED, T0, T0, T0, 0, null, null, RequiresFinancialRead: true) };
        Assert.Equal(403, (await Fails(() => new NarrativeJobHandlers(Admin(Read), jobs, new Package()).Handle(new GetEngagementNarrativeJobQuery(_tenant, jobs.Stored.JobId), default))).Status);
    }

    private static EngagementNarrativeJob Leased(Guid tenant) => new() { JobId = Guid.NewGuid(), TenantId = tenant, CompanyId = Guid.NewGuid(), Attempts = 1 };

    [Fact, UnitCase("FN-058-02", "UTCID06", "N", Pre = "All AI model slots busy (AI_BUSY)", Input = "worker runs the job",
        Return = "Job deferred for a later attempt; not failed")]
    public async Task FN058_02_UTCID06_Busy()
    {
        var jobs = new Jobs();
        await new NarrativeRunner(jobs, new Package(), new Narrative(new InsightsFailure(429, "AI_BUSY"))).RunAsync(Leased(_tenant), Guid.NewGuid(), default);
        Assert.True(jobs.Deferred);
        Assert.Null(jobs.Error);
    }

    [Fact, UnitCase("FN-058-02", "UTCID07", "A", Pre = "AI provider throws an unexpected error", Input = "worker runs the job",
        Return = "Job failed with public code AI_DEPENDENCY_UNAVAILABLE (no internal message)")]
    public async Task FN058_02_UTCID07_UnexpectedError()
    {
        var jobs = new Jobs();
        await new NarrativeRunner(jobs, new Package(), new Narrative(new InvalidOperationException("db password=..."))).RunAsync(Leased(_tenant), Guid.NewGuid(), default);
        Assert.Equal("AI_DEPENDENCY_UNAVAILABLE", jobs.Error);
    }

    [Fact, UnitCase("FN-058-02", "UTCID08", "B", Pre = "AI returned 7 observations (max 6)", Input = "validate AI assessment",
        Return = "Rejected", Exception = "InsightsFailure 502 AI_ENGAGEMENT_INVALID_RESPONSE")]
    public void FN058_02_UTCID08_TooManyObservations()
        => Assert.Equal("AI_ENGAGEMENT_INVALID_RESPONSE", Assert.Throws<InsightsFailure>(() => MemberAssessmentContract.Validate(
            new MemberAssessment(Enumerable.Repeat("Low event attendance", 7).ToList(), ["Call the member"]))).Code);

    // FN-059-01 View report by type and filter
    [Fact, UnitCase("FN-059-01", "UTCID01", "N", Pre = "Association admin of T1 with INSIGHTS_REPORT_READ", Input = "report MEMBERSHIP, October 2026 (UTC)",
        Return = "Report with observed data; MEMBERSHIP_ACTIVE = 42")]
    public async Task FN059_01_UTCID01_Report()
    {
        var report = await Reports(Admin(Read)).Handle(new GetReportQuery(_tenant, "MEMBERSHIP", October), default);
        Assert.Equal("OBSERVED_DATA", report.Availability);
        Assert.Equal(42, report.Current.Single().Value);
    }

    [Fact, UnitCase("FN-059-01", "UTCID02", "A", Pre = "Association admin without INSIGHTS_FINANCIAL_READ", Input = "report PAYMENT",
        Return = "No data", Exception = "InsightsFailure 403 FORBIDDEN")]
    public async Task FN059_01_UTCID02_PaymentWithoutFinance()
        => Assert.Equal(403, (await Fails(() => Reports(Admin(Read)).Handle(new GetReportQuery(_tenant, "PAYMENT", October), default))).Status);

    [Fact, UnitCase("FN-059-01", "UTCID03", "A", Pre = "Association admin of T1", Input = "report code REVENUE (removed type)",
        Return = "No data", Exception = "InsightsFailure 400 REPORT_NOT_SUPPORTED")]
    public async Task FN059_01_UTCID03_Unsupported()
        => Assert.Equal("REPORT_NOT_SUPPORTED", (await Fails(() => Reports(Admin(Read)).Handle(new GetReportQuery(_tenant, "REVENUE", October), default))).Code);

    [Fact, UnitCase("FN-059-01", "UTCID04", "B", Pre = "Association admin of T1", Input = "period exactly 366 days",
        Return = "Report returned")]
    public async Task FN059_01_UTCID04_Period366()
        => Assert.NotNull(await Reports(Admin(Read)).Handle(new GetReportQuery(_tenant, "MEMBERSHIP", new(October.Start, October.Start.AddDays(366))), default));

    [Fact, UnitCase("FN-059-01", "UTCID05", "B", Pre = "Association admin of T1", Input = "period 366 days + 1 second",
        Return = "No data", Exception = "InsightsFailure 400 INVALID_FILTER")]
    public async Task FN059_01_UTCID05_PeriodTooLong()
        => Assert.Equal("INVALID_FILTER", (await Fails(() => Reports(Admin(Read)).Handle(new GetReportQuery(_tenant, "MEMBERSHIP", new(October.Start, October.Start.AddDays(366).AddSeconds(1))), default))).Code);

    [Fact, UnitCase("FN-059-01", "UTCID06", "A", Pre = "Association admin of T1", Input = "period given in +07:00 offset",
        Return = "No data", Exception = "InsightsFailure 400 INVALID_FILTER")]
    public async Task FN059_01_UTCID06_NotUtc()
        => Assert.Equal("INVALID_FILTER", (await Fails(() => Reports(Admin(Read)).Handle(new GetReportQuery(_tenant, "MEMBERSHIP",
            new(new DateTimeOffset(2026, 10, 1, 7, 0, 0, TimeSpan.FromHours(7)), October.End)), default))).Code);

    // FN-059-02 Request and download report export
    [Fact, UnitCase("FN-059-02", "UTCID01", "N", Pre = "Admin of T1 with INSIGHTS_EXPORT and INSIGHTS_REPORT_READ; report has data", Input = "export MEMBERSHIP as CSV",
        Return = "Export job QUEUED")]
    public async Task FN059_02_UTCID01_Queue()
        => Assert.Equal(ExportJobStatus.QUEUED, (await Reports(Admin(Read, Export)).Handle(new QueueExportCommand(_tenant, new ExportInput("MEMBERSHIP", "CSV", October), null, null), default)).Status);

    [Fact, UnitCase("FN-059-02", "UTCID02", "A", Pre = "Admin of T1 with export permission", Input = "format DOCX",
        Return = "No job", Exception = "InsightsFailure 400 FORMAT_NOT_SUPPORTED")]
    public async Task FN059_02_UTCID02_Format()
    {
        Assert.Equal("FORMAT_NOT_SUPPORTED", (await Fails(() => Reports(Admin(Read, Export)).Handle(new QueueExportCommand(_tenant, new ExportInput("MEMBERSHIP", "DOCX", October), null, null), default))).Code);
        Assert.Equal(0, _store.Queued);
    }

    [Fact, UnitCase("FN-059-02", "UTCID03", "A", Pre = "No observed data for October", Input = "export MEMBERSHIP as XLSX",
        Return = "No job", Exception = "InsightsFailure 409 REPORT_DATA_UNAVAILABLE")]
    public async Task FN059_02_UTCID03_NoData()
    {
        _store.ObservedData = false;
        Assert.Equal("REPORT_DATA_UNAVAILABLE", (await Fails(() => Reports(Admin(Read, Export)).Handle(new QueueExportCommand(_tenant, new ExportInput("MEMBERSHIP", "XLSX", October), null, null), default))).Code);
    }

    [Fact, UnitCase("FN-059-02", "UTCID04", "N", Pre = "Export of MEMBERSHIP is READY", Input = "download export",
        Return = "CSV file report.csv")]
    public async Task FN059_02_UTCID04_Download()
        => Assert.Equal("report.csv", (await Reports(Admin(Read, Export)).Handle(new DownloadExportQuery(_tenant, _store.Ready("MEMBERSHIP").Id, false), default)).FileName);

    [Fact, UnitCase("FN-059-02", "UTCID05", "A", Pre = "Old export of removed report type LEGACY_REVENUE", Input = "get export status",
        Return = "No data", Exception = "InsightsFailure 410 REPORT_NOT_SUPPORTED")]
    public async Task FN059_02_UTCID05_RemovedType()
        => Assert.Equal(410, (await Fails(() => Reports(Admin(Read, Export)).Handle(new GetExportQuery(_tenant, _store.Ready("LEGACY_REVENUE").Id, false), default))).Status);

    [Fact, UnitCase("FN-059-02", "UTCID06", "A", Pre = "Export id unknown", Input = "download export",
        Return = "No data", Exception = "InsightsFailure 404 EXPORT_NOT_FOUND")]
    public async Task FN059_02_UTCID06_NotFound()
        => Assert.Equal("EXPORT_NOT_FOUND", (await Fails(() => Reports(Admin(Read, Export)).Handle(new DownloadExportQuery(_tenant, Guid.NewGuid(), false), default))).Code);

    // FN-060-01 Search activity log
    private static AuditFilter Filter(string? category = null, string? search = null, string? result = null) =>
        new(October.Start, October.End, category, Result: result, Search: search);
    private AuditEvent Event(Guid? tenant) => new() { AuditEventId = Guid.NewGuid(), TenantId = tenant, Category = AuditCategory.SECURITY, Action = "LOGIN", Result = "SUCCESS", OccurredAt = T0 };

    [Fact, UnitCase("FN-060-01", "UTCID01", "N", Pre = "Admin of T1 with INSIGHTS_AUDIT_READ; 1 event in T1, 1 in another tenant", Input = "search October",
        Return = "1 event of T1; audit refreshed first; no privileged-access record")]
    public async Task FN060_01_UTCID01_AssociationSearch()
    {
        _store.Events.AddRange([Event(_tenant), Event(Guid.NewGuid())]);
        var refresh = new Refresh();
        var page = await Reports(Admin(Audit), refresh).Handle(new SearchAuditQuery(_tenant, Filter(), null), default);
        Assert.Single(page.Items);
        Assert.Equal("SYNCHRONIZED", page.Synchronization!.Status);
        Assert.Empty(_store.Privileged);
    }

    [Fact, UnitCase("FN-060-01", "UTCID02", "N", Pre = "Super admin with INSIGHTS_AUDIT_READ", Input = "search log of tenant T1",
        Return = "Result returned; privileged access AUDIT_SEARCH recorded")]
    public async Task FN060_01_UTCID02_SuperAdminRecorded()
    {
        await Reports(SuperAdmin(Audit)).Handle(new SearchAuditQuery(_tenant, Filter(), Guid.NewGuid()), default);
        Assert.Equal(["AUDIT_SEARCH"], _store.Privileged);
    }

    [Fact, UnitCase("FN-060-01", "UTCID03", "A", Pre = "Caller not signed in", Input = "search log",
        Return = "No data; owner services not called", Exception = "InsightsFailure 401 UNAUTHORIZED")]
    public async Task FN060_01_UTCID03_Unauthenticated()
    {
        var refresh = new Refresh();
        Assert.Equal(401, (await Fails(() => Reports(new Actor { AccountId = null, TenantId = _tenant, Role = "ASSOCIATION_ADMIN" }, refresh).Handle(new SearchAuditQuery(_tenant, Filter(), null), default))).Status);
        Assert.Equal(0, refresh.Calls);
    }

    [Fact, UnitCase("FN-060-01", "UTCID04", "A", Pre = "Admin of T1 with INSIGHTS_AUDIT_READ", Input = "category 'HACK'",
        Return = "No data", Exception = "InsightsFailure 400 INVALID_FILTER")]
    public async Task FN060_01_UTCID04_BadCategory()
        => Assert.Equal("INVALID_FILTER", (await Fails(() => Reports(Admin(Audit)).Handle(new SearchAuditQuery(_tenant, Filter("HACK"), null), default))).Code);

    [Fact, UnitCase("FN-060-01", "UTCID05", "B", Pre = "Admin of T1 with INSIGHTS_AUDIT_READ", Input = "search text length 201",
        Return = "No data", Exception = "InsightsFailure 400 INVALID_FILTER")]
    public async Task FN060_01_UTCID05_Search201()
        => Assert.Equal("INVALID_FILTER", (await Fails(() => Reports(Admin(Audit)).Handle(new SearchAuditQuery(_tenant, Filter(search: new string('s', 201)), null), default))).Code);

    [Fact, UnitCase("FN-060-01", "UTCID06", "B", Pre = "Admin of T1 with INSIGHTS_AUDIT_READ", Input = "search text length 200; category SECURITY",
        Return = "Result returned")]
    public async Task FN060_01_UTCID06_Search200()
        => Assert.NotNull(await Reports(Admin(Audit)).Handle(new SearchAuditQuery(_tenant, Filter("SECURITY", new string('s', 200)), null), default));

    // FN-060-02 Request and download activity log export
    [Fact, UnitCase("FN-060-02", "UTCID01", "N", Pre = "Super admin with INSIGHTS_EXPORT and INSIGHTS_AUDIT_READ", Input = "export platform-wide log (no tenant)",
        Return = "Audit export job QUEUED")]
    public async Task FN060_02_UTCID01_PlatformExport()
        => Assert.Equal("AUDIT", (await Reports(SuperAdmin(Export, Audit)).Handle(new QueueExportCommand(null, null, Filter(), null), default)).Kind);

    [Fact, UnitCase("FN-060-02", "UTCID02", "A", Pre = "Admin of T1 with INSIGHTS_EXPORT but without INSIGHTS_AUDIT_READ", Input = "export log of T1",
        Return = "No job", Exception = "InsightsFailure 403 FORBIDDEN")]
    public async Task FN060_02_UTCID02_NoAuditPermission()
        => Assert.Equal(403, (await Fails(() => Reports(Admin(Export)).Handle(new QueueExportCommand(_tenant, null, Filter(), null), default))).Status);

    [Fact, UnitCase("FN-060-02", "UTCID03", "A", Pre = "Admin of T1 with export permissions", Input = "result filter 'MAYBE'",
        Return = "No job", Exception = "InsightsFailure 400 INVALID_FILTER")]
    public async Task FN060_02_UTCID03_BadResult()
        => Assert.Equal("INVALID_FILTER", (await Fails(() => Reports(Admin(Export, Audit)).Handle(new QueueExportCommand(_tenant, null, Filter(result: "MAYBE"), null), default))).Code);

    [Fact, UnitCase("FN-060-02", "UTCID04", "N", Pre = "Audit export of T1 READY", Input = "admin of T1 downloads it",
        Return = "File returned")]
    public async Task FN060_02_UTCID04_Download()
        => Assert.NotEmpty((await Reports(Admin(Export, Audit)).Handle(new DownloadExportQuery(_tenant, _store.Ready("AUDIT").Id, true), default)).Bytes);

    [Fact, UnitCase("FN-060-02", "UTCID05", "A", Pre = "Admin of T1 with export permissions", Input = "request both report and audit export in one call",
        Return = "No job", Exception = "InsightsFailure 400 INVALID_FILTER")]
    public async Task FN060_02_UTCID05_BothKinds()
        => Assert.Equal("INVALID_FILTER", (await Fails(() => Reports(Admin(Read, Export, Audit)).Handle(new QueueExportCommand(_tenant, new ExportInput("MEMBERSHIP", "CSV", October), Filter(), null), default))).Code);
}
