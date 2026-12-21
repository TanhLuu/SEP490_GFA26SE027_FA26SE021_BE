using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.UnitTests.Common;

public static class TestData
{
    /// <summary>2026-11-01 07:00 in Vietnam.</summary>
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
    /// <summary>Delegated association staff (custom role) holding only report read.</summary>
    public static TestActor Staff() => new TestActor { Role = "CUSTOM" }.Only("INSIGHTS_REPORT_READ");
    public TestActor With(params string[] permissions) { Permissions = Permissions.Concat(permissions).ToHashSet(); return this; }
    public TestActor Only(params string[] permissions) { Permissions = permissions.ToHashSet(); return this; }

    /// <summary>Callers that member support must refuse: a Super Admin, another association's admin or a caller without report read.</summary>
    public static TestActor Outsider(string kind) => kind switch
    {
        "super-admin" => SuperAdmin(),
        "other-association" => new TestActor { TenantId = Guid.NewGuid() },
        "no-report-read" => new TestActor().Only("INSIGHTS_EXPORT", "INSIGHTS_AUDIT_READ"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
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
    public int Searches { get; private set; }

    public Task<PageResult<AuditEvent>> SearchAsync(Guid? tenant, AuditFilter filter, CancellationToken ct)
    {
        Searches++;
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

/// <summary>One observed membership metric per report, or nothing when <see cref="HasData"/> is false.</summary>
public sealed class FakeReportStore : IReportStore
{
    public bool HasData { get; set; } = true;
    public List<(Guid Tenant, string Code)> Reads { get; } = [];

    public Task<ReportResult> ReportAsync(Guid tenant, string code, PeriodFilter period, CancellationToken ct)
    {
        Reads.Add((tenant, code));
        var rows = HasData ? new[] { new MetricRow("MEMBERSHIP_ACTIVE", "COUNT", "CURRENT_STATE_AT_CAPTURE", MetricDimensionType.NONE, null, null, 12, period.Start, period.End, period.End) } : [];
        return Task.FromResult(new ReportResult(code, tenant, period, rows, [], HasData ? "OBSERVED_DATA" : "NO_DATA"));
    }

    public Task CaptureAsync(OwnerMetric metric, CancellationToken ct) => Task.CompletedTask;
}

/// <summary>Export jobs owned by one account of one association, as the real store scopes them. Kind is the report family, or AUDIT.</summary>
public sealed class FakeExportStore : IExportStore
{
    private readonly Dictionary<Guid, (ExportStatus Job, Guid Owner)> _jobs = new();
    public List<(Guid? Tenant, Guid Actor, ExportInput? Report, AuditFilter? Audit, Guid? Correlation, int Capacity)> Queued { get; } = [];
    public int Lookups { get; private set; }
    public List<Guid> Downloads { get; } = [];

    public ExportStatus Add(string kind, Guid owner)
    {
        var job = new ExportStatus(Guid.NewGuid(), kind, ExportJobStatus.READY, "XLSX", TestData.T0, TestData.T0, TestData.T0.AddDays(7), "sha256");
        _jobs[job.Id] = (job, owner);
        return job;
    }

    public Task<ExportStatus> QueueAsync(Guid? tenant, Guid actor, ExportInput? report, AuditFilter? audit, CancellationToken ct, Guid? correlation = null, int capacity = 10)
    {
        Queued.Add((tenant, actor, report, audit, correlation, capacity));
        return Task.FromResult(new ExportStatus(Guid.NewGuid(), report?.ReportCode ?? "AUDIT", ExportJobStatus.QUEUED, report?.Format, TestData.T0, null, null, null));
    }

    public Task<ExportStatus?> StatusAsync(Guid id, bool audit, Guid? tenant, Guid actor, CancellationToken ct)
    {
        Lookups++;
        return Task.FromResult(_jobs.TryGetValue(id, out var row) && row.Owner == actor && (row.Job.Kind == "AUDIT") == audit ? row.Job : null);
    }

    public Task<ExportDownload> DownloadAsync(Guid id, bool audit, Guid? tenant, Guid actor, CancellationToken ct)
    {
        Downloads.Add(id);
        return Task.FromResult(new ExportDownload([1, 2, 3], "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "report.xlsx", "sha256"));
    }
}

/// <summary>Stands in for MediatR when a handler delegates the association evaluation; records what was sent.</summary>
public sealed class FakeSender(Exception? failure = null) : ISender
{
    public static readonly EngagementEvaluationResult Result = new(TestData.Tenant, TestData.T0, 6, 2, 0, 0, 0, null);
    public List<object> Sent { get; } = [];

    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken ct = default)
    {
        Sent.Add(request);
        return failure is not null ? Task.FromException<TResponse>(failure) : Task.FromResult((TResponse)(object)Result);
    }
    public Task Send<TRequest>(TRequest request, CancellationToken ct = default) where TRequest : IRequest => throw new NotSupportedException();
    public Task<object?> Send(object request, CancellationToken ct = default) => throw new NotSupportedException();
    public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken ct = default) => throw new NotSupportedException();
    public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken ct = default) => throw new NotSupportedException();
}
