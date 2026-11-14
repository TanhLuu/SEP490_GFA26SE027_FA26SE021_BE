using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.Infrastructure.External;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using static BizConnect.InsightsAudit.Infrastructure.Persistence.Stores.StoreSupport;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Stores;

public sealed class ExportStore(InsightsAuditDbContext db,
    IExportFiles files,
    TimeProvider clock,
    IConfiguration config,
    IReportStore reports,
    IAuditStore auditStore,
    ILogger<ExportStore>? logger = null,
    ICurrentActor? currentActor = null) : IExportStore
{
    private const int AuditBatch = 5000;
    private DateTimeOffset Now => Micro(clock.GetUtcNow());
    private int ConfigInt(string key, int fallback, int min, int max)
    {
        var raw = config[key];
        if (raw is null)
            return fallback;
        ReportingRules.Require(int.TryParse(raw, out var value) && value >= min && value <= max, "EXPORT_CONFIGURATION_INVALID", 503);
        return value;
    }
    public async Task<ExportStatus> QueueAsync(Guid? tenant,
        Guid actor,
        ExportInput? report,
        AuditFilter? audit,
        CancellationToken ct,
        Guid? correlation = null)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(db, "export-request:" + actor, ct);
        var queued = await db.ReportExports.CountAsync(x => x.RequestedByAccountId == actor
            && (x.Status == ExportJobStatus.QUEUED
            || x.Status == ExportJobStatus.PROCESSING),
            ct) + await db.AuditExports.CountAsync(x => x.RequestedByAccountId == actor && (x.Status == ExportJobStatus.QUEUED || x.Status == ExportJobStatus.PROCESSING),
            ct);
        ReportingRules.Require(queued < ConfigInt("Exports:MaxOutstandingPerAccount", 10, 1, 1000), "EXPORT_QUEUE_FULL", 429);
        var id = Guid.NewGuid();
        ExportStatus result;
        if (report is not null)
        {
            var job = new ReportExportJob
            {
                ReportExportJobId = id,
                TenantId = tenant ?? throw new InsightsFailure(400,
                "TENANT_SCOPE_REQUIRED"),
                RequestedByAccountId = actor,
                ReportCode = report.ReportCode,
                Format = report.Format,
                FilterJson = JsonSerializer.Serialize(report.Period,
                Json),
                Status = ExportJobStatus.QUEUED,
                RequestedAt = Now
            };
            db.ReportExports.Add(job);
            result = View(job);
        }
        else
        {
            var job = new AuditExportJob
            {
                AuditExportJobId = id,
                TenantId = tenant,
                RequestedByAccountId = actor,
                FilterJson = JsonSerializer.Serialize(audit,
                Json),
                Status = ExportJobStatus.QUEUED,
                RequestedAt = Now
            };
            db.AuditExports.Add(job);
            result = View(job);
        }
        db.AuditEvents.Add(new()
        {
            AuditEventId = ReportingRules.StableId("export-request:" + id),
            TenantId = tenant,
            Category = AuditCategory.PRIVILEGED_ACCESS,
            Action = audit is null ? "REPORT_EXPORT_REQUEST" : "AUDIT_EXPORT_REQUEST",
            ActorType = AuditActorType.ACCOUNT,
            ActorId = actor,
            ResourceType = "ExportJob",
            ResourceId = id,
            Result = "SUCCESS",
            CorrelationId = correlation,
            OccurredAt = Now,
            IngestedAt = Now,
            IpAddress = OriginIp(currentActor, actor)
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return result;
    }
    public async Task<ExportStatus?> StatusAsync(Guid id, bool audit, Guid? tenant, Guid actor, CancellationToken ct)
    {
        if (audit)
        {
            var job = await db.AuditExports.AsNoTracking().SingleOrDefaultAsync(x => x.AuditExportJobId == id && x.TenantId == tenant && x.RequestedByAccountId == actor,
                ct);
            return job is null ? null : View(job);
        }
        var report = await db.ReportExports.AsNoTracking().SingleOrDefaultAsync(x => x.ReportExportJobId == id && x.TenantId == tenant && x.RequestedByAccountId == actor,
            ct);
        return report is null ? null : View(report);
    }
    private ExportStatus View(ReportExportJob j) => new(j.ReportExportJobId,
        j.ReportCode,
        j.Status == ExportJobStatus.READY && j.ExpiresAt <= Now ? ExportJobStatus.EXPIRED : j.Status,
        j.Format,
        j.RequestedAt,
        j.CompletedAt,
        j.ExpiresAt,
        j.ChecksumSha256,
        FileName("bao-cao-" + ReportSlug(j.ReportCode), j.RequestedAt, j.Format));
    private ExportStatus View(AuditExportJob j) => new(j.AuditExportJobId,
        "AUDIT",
        j.Status == ExportJobStatus.READY && j.ExpiresAt <= Now ? ExportJobStatus.EXPIRED : j.Status,
        AuditFormat(j.ObjectKey),
        j.RequestedAt,
        j.CompletedAt,
        j.ExpiresAt,
        null,
        FileName("nhat-ky-hoat-dong", j.RequestedAt, AuditFormat(j.ObjectKey)));
    /// <summary>ASCII name with the request time in Vietnam, so downloads sort and read well.</summary>
    private static string FileName(string stem, DateTimeOffset requestedAt, string format) =>
        $"{stem}_{BizConnect.Time.VietnamTime.Local(requestedAt).ToString("dd-MM-yyyy_HHmm", CultureInfo.InvariantCulture)}.{format.ToLowerInvariant()}";
    private static string ReportSlug(string code) => code switch
    {
        "MEMBERSHIP" => "hoi-vien", "TRADE_PROMOTION" => "xuc-tien-thuong-mai", "PAYMENT" => "thanh-toan", _ => code.ToLowerInvariant()
    };
    public async Task<IReadOnlyList<ExportStatus>> ListAsync(Guid? tenant, Guid actor, int limit, CancellationToken ct)
    {
        var audits = await db.AuditExports.AsNoTracking().Where(x => x.TenantId == tenant && x.RequestedByAccountId == actor)
            .OrderByDescending(x => x.RequestedAt).Take(limit).ToListAsync(ct);
        var reports = tenant is null ? [] : await db.ReportExports.AsNoTracking()
            .Where(x => x.TenantId == tenant && x.RequestedByAccountId == actor)
            .OrderByDescending(x => x.RequestedAt).Take(limit).ToListAsync(ct);
        return audits.Select(View).Concat(reports.Select(View)).OrderByDescending(x => x.RequestedAt).Take(limit).ToArray();
    }
    /// <summary>Audit logs are exported as a formatted workbook; files written before that stay CSV.</summary>
    private static string AuditFormat(string? objectKey) => objectKey?.EndsWith(".csv", StringComparison.Ordinal) == true ? "CSV" : "XLSX";
    public async Task<ExportDownload> DownloadAsync(Guid id, bool audit, Guid? tenant, Guid actor, CancellationToken ct)
    {
        var status = await StatusAsync(id, audit, tenant, actor, ct) ?? throw new InsightsFailure(404, "EXPORT_NOT_FOUND");
        ReportingRules.Require(status.Status == ExportJobStatus.READY && status.ExpiresAt > Now, "EXPORT_NOT_READY", 409);
        var key = audit ? await db.AuditExports
            .Where(x => x.AuditExportJobId == id)
            .Select(x => x.ObjectKey)
            .SingleAsync(ct) : await db.ReportExports
            .Where(x => x.ReportExportJobId == id)
            .Select(x => x.ObjectKey)
            .SingleAsync(ct);
        var bytes = await files.ReadAsync(key!, ct);
        var checksum = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        ReportingRules.Require(status.Checksum is null || status.Checksum == checksum, "EXPORT_INTEGRITY_FAILED", 503);
        return new(bytes, status.Format switch
        {
            "PDF" => "application/pdf",
            "XLSX" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            _ => "text/csv; charset=utf-8"
        }, status.FileName, checksum);
    }
    public async Task<int> ProcessExportsAsync(CancellationToken ct)
    {
        // A session advisory lock survives transaction commit but is released on crash.
        // Other workers skip locked jobs; PROCESSING is recoverable, no lease columns needed.
        await db.Database.OpenConnectionAsync(ct);
        var done = 0;
        try
        {
            var expiredReports = await db.ReportExports
            .Where(x => x.Status == ExportJobStatus.READY
            && x.ExpiresAt <= Now)
            .OrderBy(x => x.ExpiresAt)
            .Take(20)
            .ToArrayAsync(ct);
            var expiredAudits = await db.AuditExports
            .Where(x => x.Status == ExportJobStatus.READY
            && x.ExpiresAt <= Now)
            .OrderBy(x => x.ExpiresAt)
            .Take(20)
            .ToArrayAsync(ct);
            foreach (var j in expiredReports)
            {
                files.Delete(j.ObjectKey!);
                j.Status = ExportJobStatus.EXPIRED;
            }
            foreach (var j in expiredAudits)
            {
                files.Delete(j.ObjectKey!);
                j.Status = ExportJobStatus.EXPIRED;
            }
            await db.SaveChangesAsync(ct);
            var jobs = (await db.ReportExports
            .AsNoTracking()
            .Where(x => x.Status == ExportJobStatus.QUEUED
            || x.Status == ExportJobStatus.PROCESSING)
            .OrderBy(x => x.RequestedAt)
            .Take(10)
            .Select(x => new
            {
                Id = x.ReportExportJobId,
                Audit = false
            }).ToArrayAsync(ct))
                .Concat(await db.AuditExports
            .AsNoTracking()
            .Where(x => x.Status == ExportJobStatus.QUEUED
            || x.Status == ExportJobStatus.PROCESSING)
            .OrderBy(x => x.RequestedAt)
            .Take(10)
            .Select(x => new
                {
                    Id = x.AuditExportJobId,
                    Audit = true
                }).ToArrayAsync(ct));
            foreach (var item in jobs)
            {
                var key = LockId("export-job:" + item.Id);
                var acquired = await db.Database.SqlQueryRaw<bool>("SELECT pg_try_advisory_lock({0}) AS \"Value\"", key).SingleAsync(ct);
                if (!acquired)
                    continue;
                try
                {
                    if (await ProcessAsync(item.Id, item.Audit, ct))
                        done++;
                }
                finally { await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_unlock({0})", [key], CancellationToken.None); }
            }
            return done;
        }
        finally { await db.Database.CloseConnectionAsync(); }
    }
    private async Task<bool> ProcessAsync(Guid id, bool audit, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        var aj = audit ? await db.AuditExports.SingleAsync(x => x.AuditExportJobId == id, ct) : null;
        var rj = !audit ? await db.ReportExports.SingleAsync(x => x.ReportExportJobId == id, ct) : null;
        if ((aj?.Status ?? rj!.Status) is not (ExportJobStatus.QUEUED or ExportJobStatus.PROCESSING))
            return false;
        if (aj is not null)
            aj.Status = ExportJobStatus.PROCESSING;
        else
            rj!.Status = ExportJobStatus.PROCESSING;
        await db.SaveChangesAsync(ct);
        string? objectKey = null;
        try
        {
            IReadOnlyList<string[]> rows;
            if (aj is not null)
            {
                var f = JsonSerializer.Deserialize<AuditFilter>(aj.FilterJson, Json)!;
                AuditRules.Validate(f);
                // Every matching event, read in batches; a workbook holds far more than this ceiling.
                var events = new List<AuditEvent>();
                var ceiling = ConfigInt("Exports:MaxAuditRows", 200000, 1, 1000000);
                for (var page = 1; ; page++)
                {
                    var batch = (await auditStore.SearchAsync(aj.TenantId, f with { Page = page, Size = AuditBatch }, ct)).Items;
                    events.AddRange(batch);
                    if (batch.Count < AuditBatch) break;
                    ReportingRules.Require(events.Count < ceiling, "EXPORT_LIMIT_EXCEEDED", 413);
                }
                rows = ExportSheets.Audit(events, f.Start, f.End, Now);
            }
            else
            {
                var period = JsonSerializer.Deserialize<PeriodFilter>(rj!.FilterJson, Json)!;
                ReportingCatalog.Validate(rj.ReportCode, period);
                var result = await reports.ReportAsync(rj.TenantId, rj.ReportCode, period, ct);
                ReportingRules.Require(result.Current.Count > 0 && result.Availability == "OBSERVED_DATA", "REPORT_DATA_UNAVAILABLE", 409);
                rows = ExportSheets.Report(rj.ReportCode, period, result.Current, Now);
            }
            var format = aj is not null ? AuditFormat(null) : rj!.Format;
            objectKey = id.ToString("N") + "." + format.ToLowerInvariant();
            var bytes = ExportRenderer.Render(format, rows, config["Exports:PdfFontFamily"] ?? "DejaVu Sans", aj is not null ? "Nhật ký" : "Báo cáo");
            await files.WriteAsync(objectKey, bytes, ct);
            var complete = Now;
            // Kept a week by default so earlier exports can be downloaded again from the export list.
            var expiry = complete.AddMinutes(ConfigInt("Exports:LifetimeMinutes", 10080, 1, 10080));
            ReportingRules.Require(expiry > complete, "EXPORT_LIFETIME_INVALID", 503);
            if (aj is not null)
            {
                aj.Status = ExportJobStatus.READY;
                aj.ObjectKey = objectKey;
                aj.CompletedAt = complete;
                aj.ExpiresAt = expiry;
            }
            else
            {
                rj!.Status = ExportJobStatus.READY;
                rj.ObjectKey = objectKey;
                rj.ChecksumSha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                rj.CompletedAt = complete;
                rj.ExpiresAt = expiry;
            }
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error)
        {
            logger?.LogWarning("Insights export failed: {JobId}, {FailureCode}",
            id,
            error is InsightsFailure failure ? failure.Code : "EXPORT_PROCESSING_FAILED");
            if (objectKey is not null)
            {
                try
                {
                    files.Delete(objectKey);
                }
                catch { /* Failed deletion never turns a failed job READY. */ }
            }
            if (aj is not null)
                aj.Status = ExportJobStatus.FAILED;
            else
                rj!.Status = ExportJobStatus.FAILED;
            await db.SaveChangesAsync(ct);
            return true;
        }
    }
}
