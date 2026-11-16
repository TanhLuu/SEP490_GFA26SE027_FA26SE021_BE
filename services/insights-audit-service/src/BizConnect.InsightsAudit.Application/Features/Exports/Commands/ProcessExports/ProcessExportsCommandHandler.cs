using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.Exports.Commands.ProcessExports;

public sealed class ProcessExportsCommandHandler(IExportJobStore jobs, IExportFiles files, IExportRenderer renderer,
    IReportStore reports, IAuditStore auditStore, TimeProvider clock, ExportOptions options, IExportDiagnostics diagnostics)
    : IRequestHandler<ProcessExportsCommand, int>
{
    private const int AuditBatch = 5000;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(allowIntegerValues: false) }
    };
    private DateTimeOffset Now
    {
        get { var value = clock.GetUtcNow(); return value.AddTicks(-(value.Ticks % 10)); }
    }
    public async Task<int> Handle(ProcessExportsCommand request, CancellationToken ct)
    {
        await using var session = await jobs.OpenAsync(ct);
        foreach (var item in await session.ExpiredAsync(Now, ct))
        {
            files.Delete((item.Audit?.ObjectKey ?? item.Report!.ObjectKey)!);
            SetStatus(item, ExportJobStatus.EXPIRED);
        }
        await session.SaveAsync(ct);
        var done = 0;
        foreach (var key in await session.PendingAsync(ct))
        {
            await using var lease = await session.TryLockAsync(key.Id, ct);
            if (lease is null) continue;
            var item = await session.LoadAsync(key, ct);
            if ((item.Audit?.Status ?? item.Report!.Status) is not (ExportJobStatus.QUEUED or ExportJobStatus.PROCESSING)) continue;
            SetStatus(item, ExportJobStatus.PROCESSING);
            await session.SaveAsync(ct);
            string? objectKey = null;
            try
            {
                var rows = await RowsAsync(item, ct);
                var format = item.Audit is not null ? "XLSX" : item.Report!.Format;
                objectKey = key.Id.ToString("N") + "." + format.ToLowerInvariant();
                var bytes = renderer.Render(format, rows, options.PdfFontFamily, item.Audit is not null ? "Nhật ký" : "Báo cáo");
                await files.WriteAsync(objectKey, bytes, ct);
                var complete = Now;
                var expiry = complete.AddMinutes(options.LifetimeMinutes);
                ReportingRules.Require(expiry > complete, "EXPORT_LIFETIME_INVALID", InsightsFailureKind.Unavailable);
                if (item.Audit is { } audit)
                {
                    audit.ObjectKey = objectKey; audit.CompletedAt = complete; audit.ExpiresAt = expiry;
                }
                else
                {
                    var report = item.Report!;
                    report.ObjectKey = objectKey; report.CompletedAt = complete; report.ExpiresAt = expiry;
                    report.ChecksumSha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                }
                SetStatus(item, ExportJobStatus.READY);
                await session.SaveAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception error)
            {
                diagnostics.Failed(key.Id, error is InsightsFailure failure ? failure.Code : "EXPORT_PROCESSING_FAILED");
                if (objectKey is not null) { try { files.Delete(objectKey); } catch { /* Failed cleanup must not mark a failed job ready. */ } }
                SetStatus(item, ExportJobStatus.FAILED);
                await session.SaveAsync(ct);
            }
            done++;
        }
        return done;
    }
    private async Task<IReadOnlyList<string[]>> RowsAsync(ExportWorkItem item, CancellationToken ct)
    {
        if (item.Audit is { } audit)
        {
            var filter = JsonSerializer.Deserialize<AuditFilter>(audit.FilterJson, Json)!;
            AuditRules.Validate(filter);
            var events = new List<AuditEvent>();
            for (var page = 1; ; page++)
            {
                var batch = (await auditStore.SearchAsync(audit.TenantId, filter with { Page = page, Size = AuditBatch }, ct)).Items;
                events.AddRange(batch);
                if (batch.Count < AuditBatch) break;
                ReportingRules.Require(events.Count < options.MaxAuditRows, "EXPORT_LIMIT_EXCEEDED", InsightsFailureKind.TooLarge);
            }
            return ExportSheets.Audit(events, filter.Start, filter.End, Now);
        }
        var report = item.Report!;
        var period = JsonSerializer.Deserialize<PeriodFilter>(report.FilterJson, Json)!;
        ReportingCatalog.Validate(report.ReportCode, period);
        var result = await reports.ReportAsync(report.TenantId, report.ReportCode, period, ct);
        ReportingRules.Require(result.Current.Count > 0 && result.Availability == "OBSERVED_DATA", "REPORT_DATA_UNAVAILABLE", InsightsFailureKind.Conflict);
        return ExportSheets.Report(report.ReportCode, period, result.Current, Now);
    }
    private static void SetStatus(ExportWorkItem item, ExportJobStatus status)
    {
        if (item.Audit is not null) item.Audit.Status = status;
        else item.Report!.Status = status;
    }
}
