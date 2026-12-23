using System.Text.Json;
using System.Text.RegularExpressions;
using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using static BizConnect.InsightsAudit.Infrastructure.Persistence.Stores.StoreSupport;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Stores;

public sealed class AuditStore(InsightsAuditDbContext db, TimeProvider clock, ICurrentActor? currentActor = null) : IAuditStore
{
    private DateTimeOffset Now => Micro(clock.GetUtcNow());
    private OwnerEvidence NormalizeEvidence(OwnerEvidence e)
    {
        ReportingRules.Require(e.EventId != Guid.Empty && e.PayloadVersion == 1 && e.OccurredAt.Offset == TimeSpan.Zero && e.OccurredAt <= Now.AddSeconds(30),
            "INVALID_EVIDENCE");
        ReportingRules.Require(new[] { "iam-service",
            "platform-tenant-service",
            "company-membership-service",
            "community-event-service",
            "b2b-networking-service",
            "billing-payment-service",
            "notification-service" }.Contains(e.Producer),
            "INVALID_PRODUCER");
        ReportingRules.Require(Enum.TryParse<AuditCategory>(e.Category,
            out var category) && Enum.IsDefined(category) && category.ToString() == e.Category);
        ReportingRules.Require(e.Result is "SUCCESS" or "FAILURE" or "DENIED");
        ReportingRules.Require(new[] { e.EventType,
            e.Action,
            e.ResourceType }.All(x => Regex.IsMatch(x,
            @"^[A-Za-z][A-Za-z0-9_.:-]{0,199}$")),
            "INVALID_EVIDENCE");
        ReportingRules.Require(e.TenantId != Guid.Empty && e.ResourceId != Guid.Empty && e.ActorId != Guid.Empty && e.CorrelationId != Guid.Empty,
            "INVALID_EVIDENCE");
        return e with
        {
            OccurredAt = Micro(e.OccurredAt),
            IpAddress = ReportingRules.NormalizeIpAddress(e.IpAddress)
        };
    }

    private static void RequireMatchingReplay(InboxMessage old, OwnerEvidence evidence)
    {
        ReportingRules.Require(JsonSerializer.Deserialize<OwnerEvidence>(old.Payload, Json) == evidence &&
            old.ProducerService == evidence.Producer && old.EventType == evidence.EventType,
            "EVENT_REPLAY_CONFLICT", InsightsFailureKind.Conflict);
        ReportingRules.Require(old.Status == InboxStatus.PROCESSED, "EVENT_NOT_PROCESSED", InsightsFailureKind.Conflict);
    }

    public async Task<int> IngestBatchAsync(IReadOnlyList<OwnerEvidence> evidence, CancellationToken ct)
    {
        if (evidence.Count == 0) return 0;
        var unique = new Dictionary<Guid, OwnerEvidence>();
        foreach (var item in evidence)
        {
            ct.ThrowIfCancellationRequested();
            var normalized = NormalizeEvidence(item);
            if (unique.TryGetValue(item.EventId, out var duplicate))
                ReportingRules.Require(duplicate == normalized, "EVENT_REPLAY_CONFLICT", InsightsFailureKind.Conflict);
            else unique.Add(item.EventId, normalized);
        }
        var ids = unique.Keys.ToArray();
        var existing = await db.Inbox.AsNoTracking().Where(x => ids.Contains(x.EventId))
            .ToDictionaryAsync(x => x.EventId, ct);
        foreach (var item in unique.Values)
            if (existing.TryGetValue(item.EventId, out var old)) RequireMatchingReplay(old, item);
        var missing = unique.Values.Where(x => !existing.ContainsKey(x.EventId)).ToArray();
        if (missing.Length == 0) return 0;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // All batch/single writers share event locks. Order locks consistently across overlapping batches.
        var locks = missing.Select(x => LockId("event:" + x.EventId)).Distinct().Order().ToArray();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(lock_id) FROM unnest({locks}) AS locks(lock_id) ORDER BY lock_id", ct);
        var missingIds = missing.Select(x => x.EventId).ToArray();
        var raced = await db.Inbox.AsNoTracking().Where(x => missingIds.Contains(x.EventId)).ToDictionaryAsync(x => x.EventId, ct);
        foreach (var item in missing)
        {
            if (raced.TryGetValue(item.EventId, out var old)) RequireMatchingReplay(old, item);
        }
        var added = missing.Where(x => !raced.ContainsKey(x.EventId)).ToArray();
        foreach (var item in added) StageEvidence(item);
        if (added.Length > 0) await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return added.Length;
    }

    public async Task<bool> IngestAsync(OwnerEvidence e, CancellationToken ct)
    {
        e = NormalizeEvidence(e);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(db, "event:" + e.EventId, ct);
        var old = await db.Inbox.SingleOrDefaultAsync(x => x.EventId == e.EventId, ct);
        if (old is not null)
        {
            RequireMatchingReplay(old, e);
            await tx.CommitAsync(ct);
            return false;
        }
        StageEvidence(e);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private void StageEvidence(OwnerEvidence e)
    {
        // Store only the closed, typed envelope. No extensible metadata bag or raw JSON.
        var payload = JsonSerializer.Serialize(e, Json);
        db.Inbox.Add(new()
        {
            EventId = e.EventId,
            EventType = e.EventType,
            ProducerService = e.Producer,
            AggregateType = e.ResourceType,
            AggregateId = e.ResourceId,
            PayloadVersion = e.PayloadVersion,
            Payload = payload,
            OccurredAt = e.OccurredAt,
            ReceivedAt = Now,
            ProcessedAt = Now,
            Status = InboxStatus.PROCESSED
        });
        db.AuditEvents.Add(new()
        {
            AuditEventId = e.EventId,
            TenantId = e.TenantId,
            Category = Enum.Parse<AuditCategory>(e.Category),
            Action = e.Action,
            ActorType = e.ActorId is null ? AuditActorType.SYSTEM : AuditActorType.ACCOUNT,
            ActorId = e.ActorId,
            ResourceType = e.ResourceType,
            ResourceId = e.ResourceId,
            Result = e.Result,
            CorrelationId = e.CorrelationId,
            OccurredAt = e.OccurredAt,
            IngestedAt = Now,
            IpAddress = e.IpAddress
        });
    }
    private IQueryable<AuditEvent> AuditQuery(Guid? tenant, AuditFilter f)
    {
        // A null scope is authorized platform oversight, including tenant-owned evidence.
        // Tenant callers always pass their explicit tenant after handler authorization.
        var query = db.AuditEvents.AsNoTracking().Where(x => (tenant == null || x.TenantId == tenant) && x.OccurredAt >= f.Start && x.OccurredAt < f.End);
        // Older collector runs may have copied private B2B blocks. Keep the immutable
        // evidence internally, but exclude it from both audit pages and Excel exports.
        query = query.Where(x => !(x.ResourceType == "Connection" && x.Action == "Connection_BLOCKED" &&
            db.Inbox.Any(i => i.EventId == x.AuditEventId && i.ProducerService == "b2b-networking-service")));
        if (f.Category is not null)
        {
            var category = Enum.Parse<AuditCategory>(f.Category);
            query = query.Where(x => x.Category == category);
        }
        if (f.Action is not null)
            query = query.Where(x => x.Action == f.Action);
        if (f.ResourceType is not null)
            query = query.Where(x => x.ResourceType == f.ResourceType);
        if (f.ResourceId is not null)
            query = query.Where(x => x.ResourceId == f.ResourceId);
        if (f.ActorId is not null)
            query = query.Where(x => x.ActorId == f.ActorId);
        if (f.Result is not null)
            query = query.Where(x => x.Result == f.Result);
        if (f.CorrelationId is not null)
            query = query.Where(x => x.CorrelationId == f.CorrelationId);
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var text = f.Search.Trim().ToLowerInvariant();
            var identity = Guid.TryParse(text, out var parsed) ? (Guid?)parsed : null;
            var categories = Enum.GetValues<AuditCategory>().Where(c => c.ToString().Contains(text, StringComparison.OrdinalIgnoreCase)).ToArray();
            // What people read on screen are Vietnamese labels, so the text is also looked up there.
            var labels = AuditLabels.Find(text);
            // Shared by paged reads and Excel jobs; apply before pagination and counting.
            query = query.Where(x => x.Action.ToLower().Contains(text) || x.ResourceType.ToLower().Contains(text) ||
                labels.Actions.Contains(x.Action) || labels.Resources.Contains(x.ResourceType) || labels.Categories.Contains(x.Category) || labels.Results.Contains(x.Result) ||
                categories.Contains(x.Category) || x.Result.ToLower().Contains(text) ||
                (x.IpAddress != null && x.IpAddress.ToLower().Contains(text)) ||
                (identity != null && (x.AuditEventId == identity || x.ActorId == identity ||
                    x.ResourceId == identity || x.CorrelationId == identity)));
        }
        return query.OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.AuditEventId);
    }
    public async Task<PageResult<AuditEvent>> SearchAsync(Guid? tenant, AuditFilter f, CancellationToken ct)
    {
        var query = AuditQuery(tenant, f);
        return new(await query.Skip((f.Page - 1) * f.Size).Take(f.Size).ToArrayAsync(ct), f.Page, f.Size, await query.CountAsync(ct));
    }
    public async Task PrivilegedAsync(Guid actor, Guid? tenant, string action, Guid? resource, Guid? correlation, CancellationToken ct)
    {
        db.AuditEvents.Add(new()
        {
            AuditEventId = Guid.NewGuid(),
            TenantId = tenant,
            Category = AuditCategory.PRIVILEGED_ACCESS,
            Action = action,
            ActorType = AuditActorType.ACCOUNT,
            ActorId = actor,
            ResourceType = "Insights",
            ResourceId = resource,
            Result = "SUCCESS",
            CorrelationId = correlation,
            OccurredAt = Now,
            IngestedAt = Now,
            IpAddress = OriginIp(currentActor, actor)
        });
        await db.SaveChangesAsync(ct);
    }
}
