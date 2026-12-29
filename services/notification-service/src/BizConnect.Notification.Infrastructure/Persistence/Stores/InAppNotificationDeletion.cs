using System.Data;
using BizConnect.Notification.Application.Features.MobilePush;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.Notification.Infrastructure.Persistence.Stores;

public sealed partial class InAppNotificationStore
{
    public async Task<int> DeleteAllAsync(Guid accountId, DateTimeOffset before, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        // Account-wide serialisation plus stable schema/notification ordering for concurrent clears.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({LockKey("inbox-delete", accountId)})", ct);
        var counts = await AcrossAsync(accountId, async (platformOnly, token) =>
        {
            var candidates = from r in db.NotificationRecipients
                             join n in db.Notifications on r.NotificationId equals n.NotificationId
                             where r.AccountId == accountId && r.CreatedAt <= before && n.TemplateCode == null
                                 && (!platformOnly || n.TenantId == null)
                             select new { r.NotificationRecipientId, n.NotificationId, n.SourceService, n.SourceEventId, n.TenantId };
            var rows = await candidates.AsNoTracking().OrderBy(x => x.NotificationId).ToArrayAsync(token);
            if (rows.Length == 0) return 0;
            foreach (var notice in rows.DistinctBy(x => x.NotificationId))
                if (notice.SourceEventId is { } eventId)
                    await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({LockKey(notice.SourceService, eventId)})", token);
            var recipients = rows.Select(x => x.NotificationRecipientId).ToArray();
            // The push worker locks its job through delivery. Wait for that lease before deleting recipients.
            await db.OutboxMessages.Where(x => x.EventType == FcmOptions.EventType && x.AggregateType == "NotificationRecipient"
                && x.AggregateId != null && recipients.Contains(x.AggregateId.Value)).ExecuteDeleteAsync(token);
            await db.DeliveryAttempts.Where(x => recipients.Contains(x.NotificationRecipientId)).ExecuteDeleteAsync(token);
            var count = await db.NotificationRecipients.Where(x => x.AccountId == accountId
                && recipients.Contains(x.NotificationRecipientId)).ExecuteDeleteAsync(token);
            foreach (var notice in rows.DistinctBy(x => x.NotificationId))
            {
                if (await db.NotificationRecipients.AnyAsync(x => x.NotificationId == notice.NotificationId, token)) continue;
                if (notice.SourceEventId is { } eventId)
                {
                    var scope = notice.TenantId ?? Guid.Empty;
                    // Receipt retains no account, title, body or business object. It only prevents event replay.
                    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO public.in_app_event_receipt(scope_id,producer,event_id,notification_id) VALUES ({scope},{notice.SourceService},{eventId},{notice.NotificationId}) ON CONFLICT DO NOTHING", token);
                }
                await db.Notifications.Where(x => x.NotificationId == notice.NotificationId
                    && !db.NotificationRecipients.Any(r => r.NotificationId == x.NotificationId)).ExecuteDeleteAsync(token);
            }
            return count;
        }, ct);
        await tx.CommitAsync(ct);
        return counts.Sum();
    }
}
