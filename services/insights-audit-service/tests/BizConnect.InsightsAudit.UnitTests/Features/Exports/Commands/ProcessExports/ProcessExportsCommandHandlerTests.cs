using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.Exports.Commands.ProcessExports;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Exports.Commands.ProcessExports;

/// <summary>
/// The export worker removes expired files first, then renders each queued job it can lock into a file with a checksum
/// and lifetime. A failed job leaves no partial file; a cancelled run leaves the job recoverable.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ProcessExportsCommandHandlerTests
{
    private readonly Session _jobs = new();
    private readonly Files _files = new();
    private readonly Renderer _renderer = new();
    private readonly Diagnostics _diagnostics = new();
    private readonly PagedAudit _audit = new();
    private readonly FakeReportStore _reports = new();

    private ProcessExportsCommandHandler Handler(ExportOptions? options = null) => new(_jobs, _files, _renderer,
        _reports, _audit, new FixedClock(TestData.T0), options ?? new(), _diagnostics);

    private static AuditEvent Event(DateTimeOffset at) => new()
    {
        AuditEventId = Guid.NewGuid(), TenantId = TestData.Tenant, Category = AuditCategory.ADMIN, Action = "UPDATE", ActorType = AuditActorType.ACCOUNT,
        ActorId = Guid.NewGuid(), ResourceType = "MeasurementUnit", ResourceId = Guid.NewGuid(), Result = "SUCCESS", OccurredAt = at, IngestedAt = at
    };

    /// <summary>One pending job per run: a membership report by default, or an activity log after <see cref="UseAudit"/>.</summary>
    private sealed class Session : IExportJobStore, IExportJobSession
    {
        public ReportExportJob? Report = new() { ReportExportJobId = Guid.NewGuid(), TenantId = TestData.Tenant,
            ReportCode = "MEMBERSHIP", Format = "XLSX", Status = ExportJobStatus.QUEUED,
            FilterJson = JsonSerializer.Serialize(TestData.Month) };
        public AuditExportJob? Audit;
        public List<ExportWorkItem> Expired = [];
        public bool LockAvailable = true, LeaseDisposed, SessionDisposed;

        public void UseAudit(AuditFilter filter)
        {
            Report = null;
            Audit = new() { AuditExportJobId = Guid.NewGuid(), TenantId = TestData.Tenant, Status = ExportJobStatus.QUEUED, RequestedAt = TestData.T0,
                FilterJson = JsonSerializer.Serialize(filter) };
        }

        public Task<IExportJobSession> OpenAsync(CancellationToken ct) => Task.FromResult<IExportJobSession>(this);
        public Task<IReadOnlyList<ExportWorkItem>> ExpiredAsync(DateTimeOffset now, CancellationToken ct) => Task.FromResult<IReadOnlyList<ExportWorkItem>>(Expired);
        public Task<IReadOnlyList<ExportJobKey>> PendingAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<ExportJobKey>>(
            [Audit is not null ? new(Audit.AuditExportJobId, true) : new(Report!.ReportExportJobId, false)]);
        public Task<IAsyncDisposable?> TryLockAsync(Guid id, CancellationToken ct) => Task.FromResult<IAsyncDisposable?>(LockAvailable ? new Lease(this) : null);
        public Task<ExportWorkItem> LoadAsync(ExportJobKey key, CancellationToken ct) => Task.FromResult(new ExportWorkItem(Report, Audit));
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
        public ValueTask DisposeAsync() { SessionDisposed = true; return ValueTask.CompletedTask; }
        private sealed class Lease(Session owner) : IAsyncDisposable
        { public ValueTask DisposeAsync() { owner.LeaseDisposed = true; return ValueTask.CompletedTask; } }
    }

    /// <summary>Audit search answering page by page, like the real store.</summary>
    private sealed class PagedAudit : IAuditStore
    {
        public List<AuditEvent> Events { get; } = [];
        public List<int> Pages { get; } = [];
        public Task<PageResult<AuditEvent>> SearchAsync(Guid? tenant, AuditFilter filter, CancellationToken ct)
        {
            Pages.Add(filter.Page);
            var rows = Events.Skip((filter.Page - 1) * filter.Size).Take(filter.Size).ToArray();
            return Task.FromResult(new PageResult<AuditEvent>(rows, filter.Page, filter.Size, Events.Count));
        }
        public Task PrivilegedAsync(Guid actor, Guid? tenant, string action, Guid? resource, Guid? correlation, CancellationToken ct) => Task.CompletedTask;
        public Task<bool> IngestAsync(OwnerEvidence evidence, CancellationToken ct) => Task.FromResult(true);
        public Task<int> IngestBatchAsync(IReadOnlyList<OwnerEvidence> evidence, CancellationToken ct) => Task.FromResult(evidence.Count);
    }

    private sealed class Files : IExportFiles
    {
        public List<string> Written = [], Deleted = [];
        public Exception? Failure;
        public Action? BeforeWrite;
        public Task WriteAsync(string key, byte[] bytes, CancellationToken ct)
        { Written.Add(key); BeforeWrite?.Invoke(); if (Failure is not null) throw Failure; return Task.CompletedTask; }
        public Task<byte[]> ReadAsync(string key, CancellationToken ct) => throw new NotSupportedException();
        public void Delete(string key) => Deleted.Add(key);
    }

    private sealed class Renderer : IExportRenderer
    {
        public int Calls;
        public string? SheetName;
        public IReadOnlyList<string[]>? Rows;
        public byte[] Render(IReadOnlyList<string[]> rows, string sheetName)
        { Calls++; (Rows, SheetName) = (rows, sheetName); return [1, 2, 3]; }
    }

    private sealed class Diagnostics : IExportDiagnostics
    { public List<string> Failures = []; public void Failed(Guid job, string code) => Failures.Add(code); }

    [Trait("Type", "N")]
    [Fact]
    public async Task CompletedReportKeepsChecksumLifetimeAndReleasesTheLock()
    {
        Assert.Equal(1, await Handler().Handle(new(), default));

        Assert.Equal(ExportJobStatus.READY, _jobs.Report!.Status);
        // The default lifetime is seven days from completion.
        Assert.Equal((TestData.T0, TestData.T0.AddDays(7)), (_jobs.Report.CompletedAt, _jobs.Report.ExpiresAt));
        Assert.Equal(Convert.ToHexString(SHA256.HashData(new byte[] { 1, 2, 3 })).ToLowerInvariant(), _jobs.Report.ChecksumSha256);
        Assert.Equal(_jobs.Report.ObjectKey, Assert.Single(_files.Written));
        Assert.True(_jobs.LeaseDisposed && _jobs.SessionDisposed);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ActivityLogAboveTheRowLimitFailsWithoutAFile()
    {
        _jobs.UseAudit(TestData.AuditMonth);
        _audit.Events.AddRange(Enumerable.Range(0, 5000).Select(i => Event(TestData.T0.AddMinutes(i))));

        await Handler(new ExportOptions(MaxAuditRows: 5000)).Handle(new(), default);

        Assert.Equal(ExportJobStatus.FAILED, _jobs.Audit!.Status);
        Assert.Equal("EXPORT_LIMIT_EXCEEDED", Assert.Single(_diagnostics.Failures));
        Assert.Equal((0, 0), (_renderer.Calls, _files.Written.Count));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task JobLockedByAnotherWorkerIsNotRenderedOrChanged()
    {
        _jobs.LockAvailable = false;

        Assert.Equal(0, await Handler().Handle(new(), default));

        Assert.Equal(ExportJobStatus.QUEUED, _jobs.Report!.Status);
        Assert.Equal((0, 0), (_renderer.Calls, _files.Written.Count));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task CancellationLeavesTheJobRecoverable()
    {
        using var stop = new CancellationTokenSource();
        _files.BeforeWrite = stop.Cancel;
        _files.Failure = new OperationCanceledException(stop.Token);

        await Assert.ThrowsAsync<OperationCanceledException>(() => Handler().Handle(new(), stop.Token));

        // PROCESSING jobs are picked up again by the next run.
        Assert.Equal(ExportJobStatus.PROCESSING, _jobs.Report!.Status);
        Assert.Empty(_diagnostics.Failures);
        Assert.True(_jobs.LeaseDisposed && _jobs.SessionDisposed);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ExpiredFileIsDeletedAndTheJobMarkedExpired()
    {
        var expired = new AuditExportJob { ObjectKey = "old.xlsx", Status = ExportJobStatus.READY };
        _jobs.Expired.Add(new(null, expired));

        await Handler().Handle(new(), default);

        Assert.Equal(ExportJobStatus.EXPIRED, expired.Status);
        Assert.Contains("old.xlsx", _files.Deleted);
    }
}
