using System.Text.Json;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.Exports.Commands.ProcessExports;

public sealed class ProcessExportsCommandHandler(IExportJobStore jobs, IExportFiles files, IExportRenderer renderer,
    IAuditStore auditStore, IAuditActorNames names, TimeProvider clock, ExportOptions options, IExportDiagnostics diagnostics)
    : IRequestHandler<ProcessExportsCommand, int>
{
    private const int AuditBatch = 5000;
    private const int NameBatch = 50;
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
            files.Delete(item.ObjectKey!);
            item.Status = ExportJobStatus.EXPIRED;
        }
        await session.SaveAsync(ct);
        var done = 0;
        foreach (var id in await session.PendingAsync(ct))
        {
            await using var lease = await session.TryLockAsync(id, ct);
            if (lease is null) continue;
            var item = await session.LoadAsync(id, ct);
            if (item.Status is not (ExportJobStatus.QUEUED or ExportJobStatus.PROCESSING)) continue;
            item.Status = ExportJobStatus.PROCESSING;
            await session.SaveAsync(ct);
            string? objectKey = null;
            try
            {
                var rows = await RowsAsync(item, ct);
                objectKey = id.ToString("N") + ".xlsx";
                var bytes = renderer.Render(rows, "Nhật ký");
                await files.WriteAsync(objectKey, bytes, ct);
                var complete = Now;
                var expiry = complete.AddMinutes(options.LifetimeMinutes);
                ReportingRules.Require(expiry > complete, "EXPORT_LIFETIME_INVALID", InsightsFailureKind.Unavailable);
                item.ObjectKey = objectKey; item.CompletedAt = complete; item.ExpiresAt = expiry;
                item.Status = ExportJobStatus.READY;
                await session.SaveAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception error)
            {
                diagnostics.Failed(id, error is InsightsFailure failure ? failure.Code : "EXPORT_PROCESSING_FAILED");
                if (objectKey is not null) { try { files.Delete(objectKey); } catch { /* Failed cleanup must not mark a failed job ready. */ } }
                item.Status = ExportJobStatus.FAILED;
                await session.SaveAsync(ct);
            }
            done++;
        }
        return done;
    }
    private async Task<IReadOnlyList<string[]>> RowsAsync(AuditExportJob job, CancellationToken ct)
    {
        var filter = JsonSerializer.Deserialize<AuditFilter>(job.FilterJson, Json)!;
        AuditRules.Validate(filter);
        var events = new List<AuditEvent>();
        for (var page = 1; ; page++)
        {
            var batch = (await auditStore.SearchAsync(job.TenantId, filter with { Page = page, Size = AuditBatch }, ct)).Items;
            events.AddRange(batch);
            if (batch.Count < AuditBatch) break;
            ReportingRules.Require(events.Count < options.MaxAuditRows, "EXPORT_LIMIT_EXCEEDED", InsightsFailureKind.TooLarge);
        }
        return ExportSheets.Audit(events, filter.Start, filter.End, Now, await NamesAsync(job.TenantId, events, ct));
    }

    /// <summary>Names make the file readable but are not evidence: when an owner service cannot answer, the file is still produced.</summary>
    private async Task<AuditNames> NamesAsync(Guid? tenant, IReadOnlyList<AuditEvent> events, CancellationToken ct)
    {
        Dictionary<Guid, AuditActorLabel>? people = [];
        try
        {
            foreach (var ids in events.Where(x => x.ActorType == AuditActorType.ACCOUNT && x.ActorId is not null).Select(x => x.ActorId!.Value).Distinct().Chunk(NameBatch))
                foreach (var label in await names.ReadAsync(tenant, ids, ct)) people[label.AccountId] = label;
        }
        catch (InsightsFailure) { people = null; }
        if (tenant is not null) return new(people, null);
        var associations = new Dictionary<Guid, string>();
        try
        {
            foreach (var ids in events.Where(x => x.TenantId is not null).Select(x => x.TenantId!.Value).Distinct().Chunk(NameBatch))
                foreach (var (id, name) in await names.AssociationsAsync(ids, ct)) associations[id] = name;
        }
        catch (InsightsFailure) { /* Names already read are kept; the others say so in their cells. */ }
        return new(people, associations);
    }
}
