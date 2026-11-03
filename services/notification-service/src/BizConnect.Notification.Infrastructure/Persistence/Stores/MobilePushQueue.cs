using BizConnect.Notification.Application.Features.MobilePush;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BizConnect.Notification.Infrastructure.Persistence.Stores;

public sealed class MobilePushQueue(NotificationDbContext db, PushTokenProtection protection) : IMobilePushQueue
{
    public async Task<IMobilePushLease?> ClaimNextAsync(int attemptLimit, DateTimeOffset now, CancellationToken ct)
    {
        var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var job = await db.OutboxMessages.FromSqlInterpolated($"""
                SELECT * FROM public.outbox_message WHERE event_type = {FcmOptions.EventType}
                AND (status = 'PENDING' OR (status = 'FAILED' AND retry_count < {attemptLimit}
                    AND occurred_at + make_interval(secs => LEAST(3600, 10 * power(2, LEAST(retry_count, 8)))) <= {now}))
                ORDER BY occurred_at,event_id LIMIT 1 FOR UPDATE SKIP LOCKED
                """).SingleOrDefaultAsync(ct);
            if (job is null) { await tx.DisposeAsync(); return null; }
            // The recipient lives with its notification: in the association's schema when storage is isolated (jobs written
            // before tenancy carry no association and read public). Outbox and device tokens are platform-wide (public).
            var association = TenantData.ForMessage(job.Payload.RootElement.GetRawText());
            return new Lease(db, protection, tx, association, job, attemptLimit);
        }
        catch { await tx.DisposeAsync(); throw; }
    }

    private sealed class Lease(NotificationDbContext db, PushTokenProtection protection, IDbContextTransaction tx, IDisposable association,
        OutboxMessage job, int attemptLimit) : IMobilePushLease
    {
        private DeviceToken? device;
        public DateTimeOffset OccurredAt => job.OccurredAt;

        public async Task<MobilePushTarget> LoadTargetAsync(string? defaultProjectId, CancellationToken ct)
        {
            var payload = job.Payload.RootElement;
            var project = payload.TryGetProperty("projectId", out var value) ? value.GetString() : defaultProjectId;
            var recipientId = payload.GetProperty("recipientId").GetGuid();
            var deviceId = payload.GetProperty("deviceId").GetGuid();
            // Row lock serializes account reassignment/revocation with delivery to a shared installation.
            device = await db.DeviceTokens.FromSqlInterpolated($"SELECT * FROM public.device_token WHERE device_token_id = {deviceId} FOR UPDATE")
                .SingleOrDefaultAsync(ct);
            var recipient = await db.NotificationRecipients.AsNoTracking().SingleOrDefaultAsync(x => x.NotificationRecipientId == recipientId, ct);
            var notification = recipient is null ? null : await db.Notifications.AsNoTracking().SingleOrDefaultAsync(x => x.NotificationId == recipient.NotificationId, ct);
            var optedOut = recipient is not null && notification is not null && await db.NotificationPreferences.AnyAsync(x =>
                x.AccountId == recipient.AccountId && x.TopicCode == notification.TopicCode && x.Channel == NotificationChannel.PUSH && !x.IsEnabled, ct);
            return new(project, recipientId,
                device is null ? null : new(device.AccountId, device.Platform == DevicePlatform.ANDROID && device.Status == DeviceTokenStatus.ACTIVE, device.LastSeenAt),
                recipient is null || notification is null ? null : new(recipient.AccountId, recipient.InAppStatus == RecipientStatus.UNREAD, optedOut,
                    notification.TopicCode, notification.Title, notification.Body));
        }

        public string DeviceToken() => protection.Unprotect(device!.TokenCiphertext);

        public void MarkDeviceInvalid() => device!.Status = DeviceTokenStatus.INVALID;

        public void Complete(string? skippedReason, DateTimeOffset now)
        { job.Status = OutboxStatus.PUBLISHED; job.PublishedAt = now < job.OccurredAt ? job.OccurredAt : now; job.LastError = skippedReason; }

        public void Fail(string code, bool final = false)
        { if (final) job.RetryCount = attemptLimit; job.Status = OutboxStatus.FAILED; job.RetryCount++; job.LastError = code; }

        public async Task SaveAsync(CancellationToken ct)
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        public async ValueTask DisposeAsync()
        {
            association.Dispose();
            await tx.DisposeAsync();
        }
    }
}
