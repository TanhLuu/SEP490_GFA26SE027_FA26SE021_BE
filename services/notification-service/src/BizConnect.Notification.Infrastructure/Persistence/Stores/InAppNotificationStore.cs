using System.Data;
using System.Text.Json;
using BizConnect.Notification.Application.Features.MobilePush;
using System.Security.Cryptography;
using System.Text;
using BizConnect.Notification.Application.Features.InAppNotifications;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Infrastructure.Persistence;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NotificationRecord = BizConnect.Notification.Domain.Entities.Notification;

namespace BizConnect.Notification.Infrastructure.Persistence.Stores;

/// <summary>In-app notifications. An association's notifications are kept in its schema; notifications without an
/// association stay in public. An account's inbox spans both: public and the schemas of the associations that have
/// notified it (<see cref="AccountTenants"/>).</summary>
public sealed partial class InAppNotificationStore(NotificationDbContext db, IFcmRuntimeConfigurationSource push, TenantFanOut? fanOut = null)
    : IInAppNotificationStore
{
    public async Task<(InAppNotificationResult Result, IReadOnlyList<CreatedInAppNotification> Created)> CreateAsync(
        string producer, InAppNotificationRequest request, DateTimeOffset now, CancellationToken ct)
    {
        using var storage = request.TenantId is { } tenant ? TenantData.ForTenant(tenant) : TenantData.ForSystem();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            // One producer event creates one notification even under concurrent retries.
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({LockKey(producer, request.EventId)})", ct);
            var existing = await FindAsync(producer, request.EventId, request.TenantId, ct);
            if (existing is not null) return (existing, []);

            var notification = new NotificationRecord
            {
                NotificationId = Guid.NewGuid(), TenantId = request.TenantId, TopicCode = request.TopicCode,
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
                            Payload = JsonDocument.Parse(JsonSerializer.Serialize(new {recipientId = recipient.NotificationRecipientId, deviceId = device.DeviceTokenId,
                                projectId = pushState.ProjectId, tenantId = notification.TenantId}))});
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
            var existing = await FindAsync(producer, request.EventId, request.TenantId, ct) ?? throw new InvalidOperationException("Notification replay not found.");
            return (existing, []);
        }
    }

    private async Task<InAppNotificationResult?> FindAsync(string producer, Guid eventId, Guid? tenant, CancellationToken ct)
    {
        var scope = tenant ?? Guid.Empty;
        var deleted = await db.Database.SqlQuery<Guid>($"SELECT notification_id AS \"Value\" FROM public.in_app_event_receipt WHERE scope_id={scope} AND producer={producer} AND event_id={eventId}")
            .SingleOrDefaultAsync(ct);
        if (deleted != Guid.Empty) return new(deleted, true, 0);
        var row = await db.Notifications.AsNoTracking()
            .Where(x => x.SourceService == producer && x.SourceEventId == eventId)
            .Select(x => new { x.NotificationId, Count = db.NotificationRecipients.Count(r => r.NotificationId == x.NotificationId) })
            .SingleOrDefaultAsync(ct);
        return row is null ? null : new(row.NotificationId, true, row.Count);
    }

    private bool Isolated => fanOut is not null;

    /// <summary>Runs <paramref name="query"/> where the account's notifications are: in public for notifications without
    /// an association (<c>platformOnly</c>) and then in each association that has notified it; once without schemas (tests).</summary>
    private async Task<List<T>> AcrossAsync<T>(Guid accountId, Func<bool, CancellationToken, Task<T>> query, CancellationToken ct)
    {
        if (!Isolated) return [await query(false, ct)];
        var results = new List<T>();
        using (TenantData.ForSystem()) results.Add(await query(true, ct));
        foreach (var tenant in (await fanOut!.ReadyTenantsAsync(AccountTenants.Index, [accountId], ct)).Order())
            using (TenantData.ForTenant(tenant)) results.Add(await query(false, ct));
        return results;
    }

    private IQueryable<InAppNotificationView> Inbox(Guid accountId, bool unreadOnly, Guid? recipientId = null, bool platformOnly = false) =>
        from recipient in db.NotificationRecipients.AsNoTracking()
        join notification in db.Notifications.AsNoTracking() on recipient.NotificationId equals notification.NotificationId
        where recipient.AccountId == accountId && (recipientId == null || recipient.NotificationRecipientId == recipientId) && recipient.InAppStatus != RecipientStatus.ARCHIVED &&
              (!platformOnly || notification.TenantId == null) &&
              notification.TemplateCode == null && (!unreadOnly || recipient.InAppStatus == RecipientStatus.UNREAD)
        orderby notification.CreatedAt descending, recipient.NotificationRecipientId
        select new InAppNotificationView(recipient.NotificationRecipientId, notification.TopicCode, notification.TenantId,
            notification.Title!, notification.Body!, notification.SourceObjectType, notification.SourceObjectId,
            notification.CreatedAt, recipient.ReadAt);

    public async Task<InAppNotificationPage> ListAsync(Guid accountId, bool unreadOnly, int page, int pageSize, CancellationToken ct)
    {
        if (!Isolated)
        {
            var query = Inbox(accountId, unreadOnly);
            var total = await query.CountAsync(ct);
            var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct);
            return new(items, page, pageSize, total, await UnreadCountAsync(accountId, ct));
        }
        // Each place returns its newest page*pageSize; the merged order is the single-table order (uuid order = canonical text).
        var parts = await AcrossAsync(accountId, async (platformOnly, token) =>
        {
            var query = Inbox(accountId, unreadOnly, null, platformOnly);
            return (Total: await query.CountAsync(token), Unread: await Inbox(accountId, true, null, platformOnly).CountAsync(token),
                Items: await query.Take(page * pageSize).ToArrayAsync(token));
        }, ct);
        var merged = parts.SelectMany(p => p.Items).OrderByDescending(x => x.CreatedAt)
            .ThenBy(x => x.NotificationId.ToString("D"), StringComparer.Ordinal).Skip((page - 1) * pageSize).Take(pageSize).ToArray();
        return new(merged, page, pageSize, parts.Sum(p => p.Total), parts.Sum(p => p.Unread));
    }

    public async Task<InAppNotificationView?> GetAsync(Guid accountId, Guid id, CancellationToken ct) =>
        (await AcrossAsync(accountId, (platformOnly, token) => Inbox(accountId, false, id, platformOnly).SingleOrDefaultAsync(token), ct))
            .FirstOrDefault(x => x is not null);

    public async Task<int> UnreadCountAsync(Guid accountId, CancellationToken ct) =>
        (await AcrossAsync(accountId, (platformOnly, token) => Inbox(accountId, true, null, platformOnly).CountAsync(token), ct)).Sum();

    public async Task<bool> MarkReadAsync(Guid accountId, Guid notificationId, DateTimeOffset now, CancellationToken ct) =>
        (await AcrossAsync(accountId, async (platformOnly, token) =>
        {
            var row = await (from recipient in db.NotificationRecipients
                             join notification in db.Notifications on recipient.NotificationId equals notification.NotificationId
                             where recipient.NotificationRecipientId == notificationId && recipient.AccountId == accountId &&
                                   (!platformOnly || notification.TenantId == null)
                             select recipient).SingleOrDefaultAsync(token);
            if (row is null) return false;
            if (row.InAppStatus == RecipientStatus.UNREAD)
            {
                row.InAppStatus = RecipientStatus.READ;
                row.ReadAt = now < row.CreatedAt ? row.CreatedAt : now;
                await db.SaveChangesAsync(token);
            }
            return true;
        }, ct)).Any(found => found);

    public async Task<int> MarkAllReadAsync(Guid accountId, DateTimeOffset now, CancellationToken ct) =>
        (await AcrossAsync(accountId, (platformOnly, token) =>
            db.NotificationRecipients.Where(x => x.AccountId == accountId && x.InAppStatus == RecipientStatus.UNREAD && x.CreatedAt <= now &&
                    (!platformOnly || db.Notifications.Any(n => n.NotificationId == x.NotificationId && n.TenantId == null)))
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.InAppStatus, RecipientStatus.READ).SetProperty(x => x.ReadAt, now), token), ct)).Sum();

    private static long LockKey(string producer, Guid eventId) =>
        BitConverter.ToInt64(SHA256.HashData(Encoding.UTF8.GetBytes($"in-app:{producer}:{eventId:D}")), 0);
}
