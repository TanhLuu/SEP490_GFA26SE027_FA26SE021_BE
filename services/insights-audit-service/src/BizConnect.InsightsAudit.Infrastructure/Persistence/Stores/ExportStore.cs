using System.Globalization;
using System.Text.Json;
using System.Security.Cryptography;
using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Application.Features.Exports;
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
        AuditFilter audit,
        CancellationToken ct,
        Guid? correlation = null, int capacity = 10)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(db, "export-request:" + actor, ct);
        var queued = await db.AuditExports.CountAsync(x => x.RequestedByAccountId == actor && (x.Status == ExportJobStatus.QUEUED || x.Status == ExportJobStatus.PROCESSING),
            ct);
        ReportingRules.Require(queued < capacity, "EXPORT_QUEUE_FULL", InsightsFailureKind.RateLimited);
        var id = Guid.NewGuid();
        var job = new AuditExportJob
        {
            AuditExportJobId = id,
            TenantId = tenant,
            RequestedByAccountId = actor,
            FilterJson = JsonSerializer.Serialize(audit, Json),
            Status = ExportJobStatus.QUEUED,
            RequestedAt = Now
        };
        db.AuditExports.Add(job);
        db.AuditEvents.Add(new()
        {
            AuditEventId = ReportingRules.StableId("export-request:" + id),
            TenantId = tenant,
            Category = AuditCategory.PRIVILEGED_ACCESS,
            Action = "AUDIT_EXPORT_REQUEST",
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
        return View(job);
    }
    public async Task<ExportStatus?> StatusAsync(Guid id, Guid? tenant, Guid actor, CancellationToken ct)
    {
        var job = await db.AuditExports.AsNoTracking().SingleOrDefaultAsync(x => x.AuditExportJobId == id && x.TenantId == tenant && x.RequestedByAccountId == actor,
            ct);
        return job is null ? null : View(job);
    }
    private ExportStatus View(AuditExportJob j) => new(j.AuditExportJobId,
        "AUDIT",
        j.Status == ExportJobStatus.READY && j.ExpiresAt <= Now ? ExportJobStatus.EXPIRED : j.Status,
        "XLSX",
        j.RequestedAt,
        j.CompletedAt,
        j.ExpiresAt,
        FileName(j.RequestedAt));
    /// <summary>ASCII name with the request time in Vietnam, so downloads sort and read well.</summary>
    private static string FileName(DateTimeOffset requestedAt) =>
        $"nhat-ky-hoat-dong_{BizConnect.Time.VietnamTime.Local(requestedAt).ToString("dd-MM-yyyy_HHmm", CultureInfo.InvariantCulture)}.xlsx";
    public async Task<IReadOnlyList<ExportStatus>> ListAsync(Guid? tenant, Guid actor, int limit, CancellationToken ct)
    {
        var audits = await db.AuditExports.AsNoTracking().Where(x => x.TenantId == tenant && x.RequestedByAccountId == actor)
            .OrderByDescending(x => x.RequestedAt).Take(limit).ToListAsync(ct);
        return audits.Select(View).ToArray();
    }
    public async Task<ExportDownload> DownloadAsync(Guid id, Guid? tenant, Guid actor, CancellationToken ct)
    {
        var status = await StatusAsync(id, tenant, actor, ct) ?? throw new InsightsFailure(InsightsFailureKind.NotFound, "EXPORT_NOT_FOUND");
        ReportingRules.Require(status.Status == ExportJobStatus.READY && status.ExpiresAt > Now, "EXPORT_NOT_READY", InsightsFailureKind.Conflict);
        var key = await db.AuditExports.Where(x => x.AuditExportJobId == id).Select(x => x.ObjectKey).SingleAsync(ct);
        var bytes = await files.ReadAsync(key!, ct);
        var checksum = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        return new(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", status.FileName, checksum);
    }
}
