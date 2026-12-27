using System.Security.Cryptography;
using System.Text.Json;
using MediatR;

namespace BizConnect.Notification.Application.Features.MobilePush.Commands.DispatchMobilePush;

public sealed class DispatchMobilePushCommandHandler(IMobilePushQueue queue, IMobilePushTransport transport, FcmOptions options,
    IFcmRuntimeConfigurationSource configuration, TimeProvider clock) : IRequestHandler<DispatchMobilePushCommand, bool>
{
    public async Task<bool> Handle(DispatchMobilePushCommand request, CancellationToken ct)
    {
        var pushState = await configuration.GetStateAsync(ct);
        if (!pushState.Enabled) return false;
        var now = clock.GetUtcNow();
        await using var job = await queue.ClaimNextAsync(options.AttemptLimit, now, ct);
        if (job is null) return false;
        string? skipped = null; var reachable = true;
        if (job.OccurredAt + options.Lifetime <= now) skipped = "PUSH_EXPIRED";
        try
        {
            var target = await job.LoadTargetAsync(options.ProjectId, ct);
            if (target.ProjectId != pushState.ProjectId) skipped = "PUSH_PROJECT_CHANGED";
            var (device, notification) = (target.Device, target.Notification);
            if (device is null || notification is null || !MobilePushRules.Eligible(device.AccountId, notification.AccountId,
                    device.ActiveAndroid, notification.Unread, device.LastSeenAt, now))
                skipped = "PUSH_NO_LONGER_APPLICABLE";
            if (skipped is not null) job.Complete(skipped, now);
            else
            {
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
                deadline.CancelAfter(TimeSpan.FromSeconds(15));
                var content = MobilePushRules.Content(notification!.TopicCode, notification.Title, notification.Body);
                var result = await transport.SendAsync(job.DeviceToken(), target.RecipientId, content, job.OccurredAt + options.Lifetime - now, deadline.Token);
                if (result.Status == PushSendStatus.InvalidToken) job.MarkDeviceInvalid();
                if (result.Status is PushSendStatus.Sent or PushSendStatus.InvalidToken) job.Complete(null, now);
                else if (result.Status == PushSendStatus.Rejected) job.Fail(result.Code!, final: true);
                else { job.Fail(result.Code ?? "FCM_UNAVAILABLE"); reachable = false; }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (CryptographicException) { job.Fail("PUSH_TOKEN_KEY_UNAVAILABLE"); }
        catch (JsonException) { job.Fail("PUSH_JOB_INVALID", final: true); }
        catch { job.Fail("PUSH_DELIVERY_UNAVAILABLE"); reachable = false; }
        await job.SaveAsync(ct);
        return reachable;
    }
}
