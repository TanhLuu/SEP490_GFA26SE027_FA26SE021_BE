using BizConnect.Notification.Application.Features.MobilePush;
using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;

namespace BizConnect.Notification.Infrastructure.External;

public sealed class FirebaseMobilePushTransport(IFcmRuntimeConfigurationSource source) : IMobilePushTransport, IDisposable
{
    private readonly SemaphoreSlim gate = new(1);
    private FirebaseApp? app;
    private string? cacheKey;
    private int disposed;

    // Only creating the Firebase app is exclusive; sends share it and run side by side.
    private async Task<FirebaseMessaging> Messaging(FcmRuntimeConfiguration configuration, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(configuration.ProjectId)) throw new InvalidOperationException();
        await gate.WaitAsync(ct);
        try
        {
            if (app is not null && cacheKey == configuration.CacheKey) return FirebaseMessaging.GetMessaging(app);
            GoogleCredential credential;
            if (configuration.Credential is {} material)
            {
                // Imported endpoint/universe fields are never used to obtain credentials.
                var account = new ServiceAccountCredential(new ServiceAccountCredential.Initializer(material.ClientEmail)
                    {ProjectId = material.ProjectId}.FromPrivateKey(material.PrivateKey));
                credential = GoogleCredential.FromServiceAccountCredential(account);
            }
            else credential = await GoogleCredential.GetApplicationDefaultAsync(ct);
            var replacement = FirebaseApp.Create(new AppOptions {Credential = credential, ProjectId = configuration.ProjectId},
                "bizconnect-android-" + Guid.NewGuid().ToString("N"));
            app?.Delete(); app = replacement; cacheKey = configuration.CacheKey;
            return FirebaseMessaging.GetMessaging(app);
        }
        finally { gate.Release(); }
    }
    public async Task<PushSendResult> SendAsync(string token, Guid recipientId, PushContent content, TimeSpan remainingLifetime, CancellationToken ct)
    {
        try
        {
            var configuration = await source.GetRuntimeAsync(ct);
            if (!configuration.Enabled) return new(PushSendStatus.Retry, "FCM_DISABLED");
            var messaging = await Messaging(configuration, ct);
            await messaging.SendAsync(new Message {
                Fid = token,
                Notification = new FirebaseAdmin.Messaging.Notification {Title = content.Title, Body = content.Body},
                Data = new Dictionary<string,string> { ["notificationId"] = recipientId.ToString("D") },
                Android = new AndroidConfig {TimeToLive = remainingLifetime, Priority = Priority.High,
                    // EventTimestamp is a non-nullable DateTime: left unset it is sent as 0001-01-01, so Android
                    // showed the year 1 and sorted the notification below every other one.
                    Notification = new AndroidNotification {ChannelId = content.ChannelId, Tag = recipientId.ToString("N"), Icon = "ic_stat_notification",
                        EventTimestamp = DateTime.UtcNow}}
            }, ct);
            return new(PushSendStatus.Sent);
        }
        catch (FirebaseMessagingException e)
        {
            return e.MessagingErrorCode switch {
                MessagingErrorCode.Unregistered => new(PushSendStatus.InvalidToken, "FCM_UNREGISTERED"),
                MessagingErrorCode.SenderIdMismatch => new(PushSendStatus.Retry, "FCM_PROJECT_MISMATCH"),
                MessagingErrorCode.InvalidArgument => new(PushSendStatus.Rejected, "FCM_INVALID_MESSAGE"),
                _ => new(PushSendStatus.Retry, "FCM_UNAVAILABLE")
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { return new(PushSendStatus.Retry, "FCM_NOT_CONFIGURED_OR_UNAVAILABLE"); }
    }
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        app?.Delete(); app = null; gate.Dispose();
    }
}
