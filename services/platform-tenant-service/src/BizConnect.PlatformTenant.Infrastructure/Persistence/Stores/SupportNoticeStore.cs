using Microsoft.EntityFrameworkCore;
using BizConnect.PlatformTenant.Application.Features.SupportNotifications;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;

public sealed class SupportNoticeStore(PlatformTenantDbContext db) : ISupportNoticeOutbox, ISupportNoticeReader
{
    public async Task<ClaimedNotice?> ClaimNextAsync(IReadOnlyList<string> eventTypes, DateTimeOffset now, TimeSpan lease, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var types = eventTypes.ToArray();
        var notice = await db.OutboxMessages.FromSqlInterpolated($"""
            SELECT * FROM outbox_messages WHERE event_type = ANY({types})
            AND (status='PENDING' OR (status='FAILED' AND next_attempt_at <= {now}))
            AND (lease_until IS NULL OR lease_until <= {now}) ORDER BY occurred_at,event_id
            LIMIT 1 FOR UPDATE SKIP LOCKED
            """).SingleOrDefaultAsync(ct);
        if (notice is null)
            return null;
        notice.Claim(Guid.NewGuid(), now, lease);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(notice.EventId, notice.ClaimToken!.Value, notice.EventType, notice.Payload, notice.RetryCount);
    }

    public async Task CompleteAsync(ClaimedNotice notice, string? error, DateTimeOffset now, CancellationToken ct)
    {
        var owned = db.OutboxMessages.Where(x => x.EventId == notice.EventId && x.ClaimToken == notice.ClaimToken && x.LeaseUntil > now);
        if (error is null)
            await owned.ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, OutboxMessageStatus.PUBLISHED).SetProperty(x => x.PublishedAt, now).SetProperty(x => x.ClaimToken, (Guid?)null).SetProperty(x => x.LeaseUntil, (DateTimeOffset?)null).SetProperty(x => x.NextAttemptAt, (DateTimeOffset?)null).SetProperty(x => x.LastError, (string?)null), ct);
        else
            await owned.ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, OutboxMessageStatus.FAILED).SetProperty(x => x.RetryCount, x => x.RetryCount + 1).SetProperty(x => x.LastError, error).SetProperty(x => x.NextAttemptAt, (DateTimeOffset?)now.AddMinutes(Math.Min(60, 1 + notice.RetryCount * 2))).SetProperty(x => x.ClaimToken, (Guid?)null).SetProperty(x => x.LeaseUntil, (DateTimeOffset?)null), ct);
        db.ChangeTracker.Clear();
    }

    public Task<TenantSubscription> SubscriptionAsync(Guid tenantId, Guid subscriptionId, CancellationToken ct) =>
        db.TenantSubscriptions.AsNoTracking().SingleAsync(s => s.SubscriptionId == subscriptionId && s.TenantId == tenantId, ct);

    public Task<TenantSubscription[]> SubscriptionsAsync(Guid tenantId, CancellationToken ct) =>
        db.TenantSubscriptions.AsNoTracking().Where(s => s.TenantId == tenantId).ToArrayAsync(ct);

    public Task<bool> CanRenewAsync(Guid tenantId, CancellationToken ct) =>
        db.Tenants.AsNoTracking().AnyAsync(t => t.TenantId == tenantId && (t.Status == TenantStatus.ACTIVE || t.Status == TenantStatus.SUSPENDED), ct);

    public Task<Tenant> TenantAsync(Guid tenantId, CancellationToken ct) =>
        db.Tenants.AsNoTracking().SingleAsync(t => t.TenantId == tenantId, ct);

    public Task<Guid[]> AssignedAdministratorsAsync(Guid tenantId, CancellationToken ct) =>
        db.AssociationRegistrations.AsNoTracking().Where(r => r.ApprovedTenantId == tenantId).Select(r => r.SubmittedByAccountId).Distinct().ToArrayAsync(ct);

    public Task<SupportMessageKind> MessageKindAsync(Guid requestId, Guid messageId, CancellationToken ct) =>
        db.SupportMessages.AsNoTracking().Where(x => x.MessageId == messageId && x.SupportRequestId == requestId).Select(x => x.Kind).SingleAsync(ct);
}
