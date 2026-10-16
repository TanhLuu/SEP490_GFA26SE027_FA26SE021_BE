using System.Data;
using System.Text.Json;
using BizConnect.Notification.Application.Push;
using System.Security.Cryptography;
using System.Text;
using BizConnect.Notification.Application.InApp;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NotificationRecord = BizConnect.Notification.Domain.Entities.Notification;

namespace BizConnect.Notification.Infrastructure.InApp;

public sealed class PostgresInAppNotificationStore(NotificationDbContext db, IFcmRuntimeConfigurationSource push) : IInAppNotificationStore
{
    public async Task<(InAppNotificationResult Result, IReadOnlyList<CreatedInAppNotification> Created)> CreateAsync(
        string producer, InAppNotificationRequest request, DateTimeOffset now, CancellationToken ct)
    {
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            // One producer event creates one notification even under concurrent retries.
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({LockKey(producer, request.EventId)})", ct);
            var existing = await FindAsync(producer, request.EventId, ct);
            if (existing is not null) return (existing, []);

            var topicId = InAppTopics.TopicId(request.TopicCode);
            var topicName = InAppTopics.Catalog[request.TopicCode].Name;
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO notification_topic (notification_topic_id, code, name, is_mandatory, status)
                VALUES ({topicId}, {request.TopicCode}, {topicName}, FALSE, 'ACTIVE') ON CONFLICT DO NOTHING
                """, ct);
            var topic = await db.NotificationTopics.AsNoTracking().SingleAsync(x => x.Code == request.TopicCode, ct);

            var notification = new NotificationRecord
            {
                NotificationId = Guid.NewGuid(), TenantId = request.TenantId, NotificationTopicId = topic.NotificationTopicId,
                Title = request.Title.Trim(), Body = request.Body.Trim(), SourceService = producer, SourceEventId = request.EventId,
                SourceObjectType = request.ObjectType, SourceObjectId = request.ObjectId, CreatedAt = now
            };
            db.Notifications.Add(notification);
            var recipients = request.RecipientAccountIds.Select(account => new NotificationRecipient
            {
                NotificationRecipientId = Guid.NewGuid(), NotificationId = notification.NotificationId, AccountId = account,
                InAppStatus = RecipientStatus.UNREAD, CreatedAt = now
            }).ToArray();
            db.NotificationRecipients.AddRange(recipients);
            var pushState = await push.GetStateAsync(ct);
            if (pushState.Enabled)
            {
                var accounts = recipients.Select(r => r.AccountId).ToArray();
                var devices = await db.DeviceTokens.AsNoTracking().Where(d => accounts.Contains(d.AccountId) &&
                    d.Platform == DevicePlatform.ANDROID && d.Status == DeviceTokenStatus.ACTIVE && d.LastSeenAt >= now.AddDays(-90))
                    .Select(d => new {d.AccountId, d.DeviceTokenId}).ToArrayAsync(ct);
                foreach (var recipient in recipients)
                    foreach (var device in devices.Where(d => d.AccountId == recipient.AccountId))
                        db.OutboxMessages.Add(new() {EventId = Guid.NewGuid(), EventType = FcmOptions.EventType,
                            AggregateType = "NotificationRecipient", AggregateId = recipient.NotificationRecipientId,
                            PayloadVersion = 1, OccurredAt = now, Status = OutboxStatus.PENDING,
                            Payload = JsonDocument.Parse(JsonSerializer.Serialize(new {recipientId = recipient.NotificationRecipientId, deviceId = device.DeviceTokenId, projectId = pushState.ProjectId}))});
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            var created = recipients.Select(r => new CreatedInAppNotification(r.AccountId,
                new(r.NotificationRecipientId, request.TopicCode, notification.TenantId, notification.Title, notification.Body,
                    notification.SourceObjectType, notification.SourceObjectId, now, null))).ToArray();
            return (new(notification.NotificationId, false, recipients.Length), created);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            var existing = await FindAsync(producer, request.EventId, ct) ?? throw new InvalidOperationException("Notification replay not found.");
            return (existing, []);
        }
    }

    private async Task<InAppNotificationResult?> FindAsync(string producer, Guid eventId, CancellationToken ct)
    {
        var row = await db.Notifications.AsNoTracking()
            .Where(x => x.SourceService == producer && x.SourceEventId == eventId)
            .Select(x => new { x.NotificationId, Count = db.NotificationRecipients.Count(r => r.NotificationId == x.NotificationId) })
            .SingleOrDefaultAsync(ct);
        return row is null ? null : new(row.NotificationId, true, row.Count);
    }

    private IQueryable<InAppNotificationView> Inbox(Guid accountId, bool unreadOnly, Guid? recipientId = null) =>
        from recipient in db.NotificationRecipients.AsNoTracking()
        join notification in db.Notifications.AsNoTracking() on recipient.NotificationId equals notification.NotificationId
        join topic in db.NotificationTopics.AsNoTracking() on notification.NotificationTopicId equals topic.NotificationTopicId
        where recipient.AccountId == accountId && (recipientId == null || recipient.NotificationRecipientId == recipientId) && recipient.InAppStatus != RecipientStatus.ARCHIVED &&
              notification.TemplateCode == null && (!unreadOnly || recipient.InAppStatus == RecipientStatus.UNREAD)
        orderby notification.CreatedAt descending, recipient.NotificationRecipientId
        select new InAppNotificationView(recipient.NotificationRecipientId, topic.Code, notification.TenantId,
            notification.Title!, notification.Body!, notification.SourceObjectType, notification.SourceObjectId,
            notification.CreatedAt, recipient.ReadAt);

    public async Task<InAppNotificationPage> ListAsync(Guid accountId, bool unreadOnly, int page, int pageSize, CancellationToken ct)
    {
        var query = Inbox(accountId, unreadOnly);
        var total = await query.CountAsync(ct);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct);
        return new(items, page, pageSize, total, await UnreadCountAsync(accountId, ct));
    }

    public Task<InAppNotificationView?> GetAsync(Guid accountId, Guid id, CancellationToken ct) =>
        Inbox(accountId, false, id).SingleOrDefaultAsync(ct);

    public Task<int> UnreadCountAsync(Guid accountId, CancellationToken ct) => Inbox(accountId, true).CountAsync(ct);

    public async Task<bool> MarkReadAsync(Guid accountId, Guid notificationId, DateTimeOffset now, CancellationToken ct)
    {
        var row = await db.NotificationRecipients.SingleOrDefaultAsync(x => x.NotificationRecipientId == notificationId && x.AccountId == accountId, ct);
        if (row is null) return false;
        if (row.InAppStatus == RecipientStatus.UNREAD)
        {
            row.InAppStatus = RecipientStatus.READ;
            row.ReadAt = now < row.CreatedAt ? row.CreatedAt : now;
            await db.SaveChangesAsync(ct);
        }
        return true;
    }

    public Task<int> MarkAllReadAsync(Guid accountId, DateTimeOffset now, CancellationToken ct) =>
        db.NotificationRecipients.Where(x => x.AccountId == accountId && x.InAppStatus == RecipientStatus.UNREAD && x.CreatedAt <= now)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.InAppStatus, RecipientStatus.READ).SetProperty(x => x.ReadAt, now), ct);

    private static long LockKey(string producer, Guid eventId) =>
        BitConverter.ToInt64(SHA256.HashData(Encoding.UTF8.GetBytes($"in-app:{producer}:{eventId:D}")), 0);
}
