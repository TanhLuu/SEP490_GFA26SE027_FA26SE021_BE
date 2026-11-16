using System.Globalization;
using System.Text.Json;
using System.Security.Cryptography;
using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.Infrastructure.External;
using Microsoft.EntityFrameworkCore;
using static BizConnect.InsightsAudit.Infrastructure.Persistence.Stores.StoreSupport;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Stores;

public sealed class ExportStore(InsightsAuditDbContext db,
    IExportFiles files,
    TimeProvider clock,
    ICurrentActor? currentActor = null) : IExportStore
{
    private DateTimeOffset Now => Micro(clock.GetUtcNow());
    public async Task<ExportStatus> QueueAsync(Guid? tenant,
        Guid actor,
        ExportInput? report,
        AuditFilter? audit,
        CancellationToken ct,
        Guid? correlation = null, int capacity = 10)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(db, "export-request:" + actor, ct);
        var queued = await db.ReportExports.CountAsync(x => x.RequestedByAccountId == actor
            && (x.Status == ExportJobStatus.QUEUED
            || x.Status == ExportJobStatus.PROCESSING),
            ct) + await db.AuditExports.CountAsync(x => x.RequestedByAccountId == actor && (x.Status == ExportJobStatus.QUEUED || x.Status == ExportJobStatus.PROCESSING),
            ct);
        ReportingRules.Require(queued < capacity, "EXPORT_QUEUE_FULL", InsightsFailureKind.RateLimited);
        var id = Guid.NewGuid();
        ExportStatus result;
        if (report is not null)
        {
            var job = new ReportExportJob
            {
                ReportExportJobId = id,
                TenantId = tenant ?? throw new InsightsFailure(InsightsFailureKind.Invalid,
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
        var status = await StatusAsync(id, audit, tenant, actor, ct) ?? throw new InsightsFailure(InsightsFailureKind.NotFound, "EXPORT_NOT_FOUND");
        ReportingRules.Require(status.Status == ExportJobStatus.READY && status.ExpiresAt > Now, "EXPORT_NOT_READY", InsightsFailureKind.Conflict);
        var key = audit ? await db.AuditExports
            .Where(x => x.AuditExportJobId == id)
            .Select(x => x.ObjectKey)
            .SingleAsync(ct) : await db.ReportExports
            .Where(x => x.ReportExportJobId == id)
            .Select(x => x.ObjectKey)
            .SingleAsync(ct);
        var bytes = await files.ReadAsync(key!, ct);
        var checksum = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        ReportingRules.Require(status.Checksum is null || status.Checksum == checksum, "EXPORT_INTEGRITY_FAILED", InsightsFailureKind.Unavailable);
        return new(bytes, status.Format switch
        {
            "PDF" => "application/pdf",
            "XLSX" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            _ => "text/csv; charset=utf-8"
        }, status.FileName, checksum);
    }
}
