using System.Text.Json;
using BizConnect.Notification.Application.Push;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Infrastructure.Persistence;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BizConnect.Notification.Infrastructure.Push;

public sealed class MobilePushDispatcher(NotificationDbContext db, PushTokenProtection protection, IMobilePushTransport transport,
    IOptions<FcmOptions> config, IFcmRuntimeConfigurationSource configuration, TimeProvider clock)
{
    public async Task<bool> DispatchOneAsync(CancellationToken ct)
    {
        var pushState = await configuration.GetStateAsync(ct);
        if (!pushState.Enabled) return false;
        var now = clock.GetUtcNow();
        var limit = config.Value.AttemptLimit;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var job = await db.OutboxMessages.FromSqlInterpolated($"""
            SELECT * FROM public.outbox_message WHERE event_type = {FcmOptions.EventType}
            AND (status = 'PENDING' OR (status = 'FAILED' AND retry_count < {limit}
                AND occurred_at + make_interval(secs => LEAST(3600, 10 * power(2, LEAST(retry_count, 8)))) <= {now}))
            ORDER BY occurred_at,event_id LIMIT 1 FOR UPDATE SKIP LOCKED
            """).SingleOrDefaultAsync(ct);
        if (job is null) return false;
        // The recipient lives with its notification: in the association's schema when storage is isolated (jobs written
        // before tenancy carry no association and read public). Outbox and device tokens are platform-wide (public).
        using var association = TenantData.ForMessage(job.Payload.RootElement.GetRawText());
        string? skipped = null;
        if (job.OccurredAt + config.Value.Lifetime <= now) skipped = "PUSH_EXPIRED";
        try
        {
            var project = job.Payload.RootElement.TryGetProperty("projectId", out var value) ? value.GetString() : config.Value.ProjectId;
            if (project != pushState.ProjectId) skipped = "PUSH_PROJECT_CHANGED";
            var recipientId = job.Payload.RootElement.GetProperty("recipientId").GetGuid();
            var deviceId = job.Payload.RootElement.GetProperty("deviceId").GetGuid();
            // Row lock serializes account reassignment/revocation with delivery to a shared installation.
            var device = await db.DeviceTokens.FromSqlInterpolated($"SELECT * FROM public.device_token WHERE device_token_id = {deviceId} FOR UPDATE")
                .SingleOrDefaultAsync(ct);
            var recipient = await db.NotificationRecipients.AsNoTracking().SingleOrDefaultAsync(x => x.NotificationRecipientId == recipientId, ct);
            var notification = recipient is null ? null : await db.Notifications.AsNoTracking().SingleOrDefaultAsync(x => x.NotificationId == recipient.NotificationId, ct);
            var optedOut = recipient is not null && notification is not null && await db.NotificationPreferences.AnyAsync(x =>
                x.AccountId == recipient.AccountId && x.NotificationTopicId == notification.NotificationTopicId && x.Channel == NotificationChannel.PUSH && !x.IsEnabled, ct);
            if (device is null || recipient is null || notification is null || !MobilePushRules.Eligible(device.AccountId, recipient.AccountId,
                    device.Platform == DevicePlatform.ANDROID && device.Status == DeviceTokenStatus.ACTIVE,
                    recipient.InAppStatus == RecipientStatus.UNREAD, optedOut, device.LastSeenAt, now))
                skipped = "PUSH_NO_LONGER_APPLICABLE";
            if (skipped is not null) Complete();
            else
            {
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
                deadline.CancelAfter(TimeSpan.FromSeconds(15));
                var topic = await db.NotificationTopics.AsNoTracking()
                    .Where(x => x.NotificationTopicId == notification!.NotificationTopicId).Select(x => x.Code).SingleOrDefaultAsync(ct);
                var content = MobilePushRules.Content(topic, notification!.Title, notification.Body);
                var result = await transport.SendAsync(protection.Unprotect(device!.TokenCiphertext), recipientId, content, job.OccurredAt + config.Value.Lifetime - now, deadline.Token);
                if (result.Status == PushSendStatus.InvalidToken) device.Status = DeviceTokenStatus.INVALID;
                if (result.Status is PushSendStatus.Sent or PushSendStatus.InvalidToken) Complete();
                else if (result.Status == PushSendStatus.Rejected) { job.RetryCount = limit; Fail(result.Code!); }
                else Fail(result.Code ?? "FCM_UNAVAILABLE");
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (System.Security.Cryptography.CryptographicException) { Fail("PUSH_TOKEN_KEY_UNAVAILABLE"); }
        catch (JsonException) { job.RetryCount = limit; Fail("PUSH_JOB_INVALID"); }
        catch { Fail("PUSH_DELIVERY_UNAVAILABLE"); }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;

        void Complete() { job.Status = OutboxStatus.PUBLISHED; job.PublishedAt = now < job.OccurredAt ? job.OccurredAt : now; job.LastError = skipped; }
        void Fail(string code) { job.Status = OutboxStatus.FAILED; job.RetryCount++; job.LastError = code; }
    }
}
public sealed class MobilePushWorker(IServiceScopeFactory scopes, ILogger<MobilePushWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                for (var i = 0; i < 20; i++)
                {
                    await using var scope = scopes.CreateAsyncScope();
                    if (!await scope.ServiceProvider.GetRequiredService<MobilePushDispatcher>().DispatchOneAsync(ct)) break;
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch { logger.LogWarning("Android push cycle failed; durable delivery will retry."); }
            try { await Task.Delay(TimeSpan.FromSeconds(5), ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
        }
    }
}
