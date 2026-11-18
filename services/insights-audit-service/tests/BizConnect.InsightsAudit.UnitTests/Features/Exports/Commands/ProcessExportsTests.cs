using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.Exports.Commands.ProcessExports;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Exports.Commands;

// FN-059-02 Request and download a report export; FN-060-02 Request and download a log export (the export worker).
public sealed class ProcessExportsTests
{
    private readonly Session _jobs = new();
    private readonly Files _files = new();
    private readonly Renderer _renderer = new();
    private readonly Diagnostics _diagnostics = new();
    private readonly PagedAudit _audit = new();
    private ProcessExportsCommandHandler Handler(ExportOptions? options = null) => new(_jobs, _files, _renderer,
        new FakeReportStore(), _audit, new Clock(), options ?? new(), _diagnostics);

    private static AuditEvent Event(string action, DateTimeOffset at, string resource = "MeasurementUnit") => new()
    {
        AuditEventId = Guid.NewGuid(), TenantId = null, Category = AuditCategory.ADMIN, Action = action, ActorType = AuditActorType.ACCOUNT,
        ActorId = Guid.NewGuid(), ResourceType = resource, ResourceId = Guid.NewGuid(), Result = "SUCCESS", OccurredAt = at, IngestedAt = at
    };

    // ---------- FN-059-02: report export ----------

    [Fact, UnitCase("FN-059-02", "UTCID03", "N", Pre = "Queued MEMBERSHIP report export with data", Input = "Export worker run",
        Return = "Job READY; file written; SHA-256 checksum; kept 7 days; job lock released")]
    public async Task FN059_02_UTCID03_CompletedReportKeepsChecksumLifetimeAndReleasesLock()
    {
        Assert.Equal(1, await Handler().Handle(new(), default));
        Assert.Equal(ExportJobStatus.READY, _jobs.Report!.Status);
        Assert.Equal(TestData.T0.AddDays(7), _jobs.Report.ExpiresAt);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(new byte[] { 1, 2, 3 })).ToLowerInvariant(), _jobs.Report.ChecksumSha256);
        Assert.Equal(_jobs.Report.ObjectKey, Assert.Single(_files.Written));
        Assert.True(_jobs.LeaseDisposed && _jobs.SessionDisposed);
    }

    [Fact, UnitCase("FN-059-02", "UTCID04", "N", Pre = "MEMBERSHIP report: 12 active members for November", Input = "Build the report file rows",
        Return = "Title 'BÁO CÁO HỘI VIÊN', period in Vietnam time, Vietnamese metric/unit/basis labels, value 12, sheet 'Báo cáo'")]
    public async Task FN059_02_UTCID04_ReportRowsAreInVietnamese()
    {
        await Handler().Handle(new(), default);
        var rows = _renderer.Rows!;
        Assert.Equal("Báo cáo", _renderer.SheetName);
        Assert.Equal("BÁO CÁO HỘI VIÊN", rows[0][0]);
        Assert.Equal(["Kỳ báo cáo", "01/11/2026 07:00:00 – 01/12/2026 07:00:00"], rows[1]);
        Assert.Equal(["Chỉ số", "Giá trị", "Đơn vị", "Phân nhóm", "Cách tính", "Ghi nhận lúc"], rows[4]);
        Assert.Equal("Hội viên đang hoạt động", rows[5][0]);
        Assert.Equal("12", rows[5][1]);
        Assert.Equal("Số lượng", rows[5][2]);
        Assert.Equal("Toàn hiệp hội", rows[5][3]);
    }

    [Fact, UnitCase("FN-059-02", "UTCID05", "A", Pre = "Queued report export locked by another worker", Input = "Export worker run",
        Return = "Not rendered; job stays QUEUED; no file")]
    public async Task FN059_02_UTCID05_JobLockedByAnotherWorkerIsNotRenderedOrChanged()
    {
        _jobs.LockAvailable = false;
        Assert.Equal(0, await Handler().Handle(new(), default));
        Assert.Equal(ExportJobStatus.QUEUED, _jobs.Report!.Status);
        Assert.Equal(0, _renderer.Calls);
        Assert.Empty(_files.Written);
    }

    [Fact, UnitCase("FN-059-02", "UTCID06", "A", Pre = "Queued report export; file storage fails", Input = "Export worker run",
        Return = "Partial file deleted; job FAILED; lock released", Exception = "Diagnostic EXPORT_PROCESSING_FAILED")]
    public async Task FN059_02_UTCID06_FailedFileWriteCleansPartialOutputAndMarksJobFailed()
    {
        _files.Failure = new IOException("test failure");
        Assert.Equal(1, await Handler().Handle(new(), default));
        Assert.Equal(ExportJobStatus.FAILED, _jobs.Report!.Status);
        Assert.Single(_files.Deleted);
        Assert.Equal("EXPORT_PROCESSING_FAILED", Assert.Single(_diagnostics.Failures));
        Assert.True(_jobs.LeaseDisposed);
    }

    [Fact, UnitCase("FN-059-02", "UTCID07", "A", Pre = "Queued report export; worker is stopping", Input = "Cancellation while the file is written",
        Return = "Job stays PROCESSING for the next run; lock released; not marked failed", Exception = "OperationCanceledException")]
    public async Task FN059_02_UTCID07_CancellationLeavesProcessingJobRecoverable()
    {
        using var stop = new CancellationTokenSource();
        _files.BeforeWrite = stop.Cancel;
        _files.Failure = new OperationCanceledException(stop.Token);
        await Assert.ThrowsAsync<OperationCanceledException>(() => Handler().Handle(new(), stop.Token));
        Assert.Equal(ExportJobStatus.PROCESSING, _jobs.Report!.Status);
        Assert.Empty(_diagnostics.Failures);
        Assert.True(_jobs.LeaseDisposed && _jobs.SessionDisposed);
    }

    [Fact, UnitCase("FN-059-02", "UTCID08", "B", Pre = "READY export whose 7-day lifetime has ended", Input = "Export worker run",
        Return = "File deleted, then job EXPIRED")]
    public async Task FN059_02_UTCID08_ExpiredFileIsDeletedBeforeJobIsMarkedExpired()
    {
        var expired = new AuditExportJob { ObjectKey = "old.xlsx", Status = ExportJobStatus.READY };
        _jobs.Expired.Add(new(null, expired));
        await Handler().Handle(new(), default);
        Assert.Equal(ExportJobStatus.EXPIRED, expired.Status);
        Assert.Contains("old.xlsx", _files.Deleted);
    }

    // ---------- FN-060-02: activity log export ----------

    [Fact, UnitCase("FN-060-02", "UTCID02", "N", Pre = "Queued activity log export; 5,003 matching events", Input = "Export worker run",
        Return = "Events read in pages of 5,000 until the last partial page; Excel file 'Nhật ký'; job READY, kept 7 days")]
    public async Task FN060_02_UTCID02_AuditExportReadsEveryPageAndCompletes()
    {
        _jobs.UseAudit(TestData.AuditMonth);
        _audit.Events.AddRange(Enumerable.Range(0, 5003).Select(i => Event("MeasurementUnit_UPDATED", TestData.T0.AddMinutes(i))));
        Assert.Equal(1, await Handler().Handle(new(), default));
        Assert.Equal([1, 2], _audit.Pages);
        Assert.Equal("Nhật ký", _renderer.SheetName);
        Assert.Equal(6 + 5003, _renderer.Rows!.Count);
        Assert.Equal(ExportJobStatus.READY, _jobs.Audit!.Status);
        Assert.Equal(TestData.T0.AddDays(7), _jobs.Audit.ExpiresAt);
        Assert.EndsWith(".xlsx", _jobs.Audit.ObjectKey);
    }

    [Fact, UnitCase("FN-060-02", "UTCID03", "N", Pre = "Activity log for November with 2 events", Input = "Build the log file rows",
        Return = "Heading: title, period and export time in Vietnam time, event count; then the column header row")]
    public async Task FN060_02_UTCID03_LogFileHasHeadingAndColumns()
    {
        _jobs.UseAudit(TestData.AuditMonth);
        _audit.Events.AddRange([Event("MeasurementUnit_CREATED", TestData.T0), Event("MeasurementUnit_DELETED", TestData.T0.AddHours(1))]);
        await Handler().Handle(new(), default);
        var rows = _renderer.Rows!;
        Assert.Equal(["NHẬT KÝ HOẠT ĐỘNG"], rows[0]);
        Assert.Equal(["Khoảng thời gian", "01/11/2026 07:00:00 – 01/12/2026 07:00:00"], rows[1]);
        Assert.Equal(["Xuất lúc", "01/11/2026 07:00:00"], rows[2]);
        Assert.Equal(["Số sự kiện", "2"], rows[3]);
        Assert.Equal(["Thời gian", "Nhóm", "Hoạt động", "Đối tượng", "Người thực hiện", "Kết quả", "Mã đối tượng", "Mã người thực hiện", "Mã truy vết"], rows[5]);
    }

    [Fact, UnitCase("FN-060-02", "UTCID04", "N", Pre = "Events MeasurementUnit_UPDATED and Company_SUSPENDED by an account, both successful", Input = "Build the log file rows",
        Return = "Vietnamese labels: 'Sửa đơn vị tính', state change 'Doanh nghiệp: tạm đình chỉ', group, actor and result")]
    public async Task FN060_02_UTCID04_ActionsAndStatesAreLabelledInVietnamese()
    {
        _jobs.UseAudit(TestData.AuditMonth);
        _audit.Events.AddRange([Event("MeasurementUnit_UPDATED", TestData.T0), Event("Company_SUSPENDED", TestData.T0.AddHours(1), "Company")]);
        await Handler().Handle(new(), default);
        var unit = _renderer.Rows![6];
        Assert.Equal(["Quản lý hệ thống và hiệp hội", "Sửa đơn vị tính", "Tài khoản", "Thành công"], new[] { unit[1], unit[2], unit[4], unit[5] });
        Assert.Equal("Doanh nghiệp: tạm đình chỉ", _renderer.Rows[7][2]);
        Assert.Equal("Doanh nghiệp", _renderer.Rows[7][3]);
    }

    [Fact, UnitCase("FN-060-02", "UTCID05", "A", Pre = "Queued activity log export; more events than the 10-row export limit", Input = "Export worker run",
        Return = "No file kept; job FAILED", Exception = "Diagnostic EXPORT_LIMIT_EXCEEDED")]
    public async Task FN060_02_UTCID05_TooManyEventsFailTheExport()
    {
        _jobs.UseAudit(TestData.AuditMonth);
        _audit.Events.AddRange(Enumerable.Range(0, 5000).Select(i => Event("MeasurementUnit_UPDATED", TestData.T0)));
        Assert.Equal(1, await Handler(new(MaxAuditRows: 10)).Handle(new(), default));
        Assert.Equal(ExportJobStatus.FAILED, _jobs.Audit!.Status);
        Assert.Equal("EXPORT_LIMIT_EXCEEDED", Assert.Single(_diagnostics.Failures));
        Assert.Empty(_files.Written);
    }

    [Fact, UnitCase("FN-060-02", "UTCID06", "A", Pre = "Queued activity log export whose stored filter has result 'MAYBE'", Input = "Export worker run",
        Return = "Log not read; job FAILED", Exception = "Diagnostic INVALID_FILTER")]
    public async Task FN060_02_UTCID06_InvalidStoredFilterFailsTheExport()
    {
        _jobs.UseAudit(TestData.AuditMonth with { Result = "MAYBE" });
        Assert.Equal(1, await Handler().Handle(new(), default));
        Assert.Equal(ExportJobStatus.FAILED, _jobs.Audit!.Status);
        Assert.Equal("INVALID_FILTER", Assert.Single(_diagnostics.Failures));
        Assert.Empty(_audit.Pages);
    }

    [Fact, UnitCase("FN-060-02", "UTCID07", "B", Pre = "Event with an action and resource that have no Vietnamese label", Input = "Build the log file rows",
        Return = "The code is shown as recorded (CUSTOM_EVENT, Widget)")]
    public async Task FN060_02_UTCID07_UnknownCodesAreShownAsRecorded()
    {
        _jobs.UseAudit(TestData.AuditMonth);
        _audit.Events.Add(Event("CUSTOM_EVENT", TestData.T0, "Widget"));
        await Handler().Handle(new(), default);
        Assert.Equal(("CUSTOM_EVENT", "Widget"), (_renderer.Rows![6][2], _renderer.Rows[6][3]));
    }

    [Fact, UnitCase("FN-060-02", "UTCID08", "B", Pre = "Event at 17:00 UTC on 01/11/2026", Input = "Build the log file rows",
        Return = "Time shown as 02/11/2026 00:00:00 (Vietnam time, next day)")]
    public async Task FN060_02_UTCID08_TimeIsShownInVietnamAtTheDayBoundary()
    {
        _jobs.UseAudit(TestData.AuditMonth);
        _audit.Events.Add(Event("MeasurementUnit_UPDATED", TestData.T0.AddHours(17)));
        await Handler().Handle(new(), default);
        Assert.Equal("02/11/2026 00:00:00", _renderer.Rows![6][0]);
    }

    private sealed class Clock : TimeProvider { public override DateTimeOffset GetUtcNow() => TestData.T0; }
    private sealed class Session : IExportJobStore, IExportJobSession
    {
        public ReportExportJob? Report = new() { ReportExportJobId = Guid.NewGuid(), TenantId = TestData.Tenant,
            ReportCode = "MEMBERSHIP", Format = "XLSX", Status = ExportJobStatus.QUEUED,
            FilterJson = JsonSerializer.Serialize(TestData.Month) };
        public AuditExportJob? Audit;
        public List<ExportWorkItem> Expired = [];
        public bool LockAvailable = true, LeaseDisposed, SessionDisposed;

        /// <summary>The queued job becomes an activity log export with this filter.</summary>
        public void UseAudit(AuditFilter filter)
        {
            Report = null;
            Audit = new() { AuditExportJobId = Guid.NewGuid(), Status = ExportJobStatus.QUEUED, RequestedAt = TestData.T0,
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
}
