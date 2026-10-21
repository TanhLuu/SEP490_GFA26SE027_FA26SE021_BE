using BizConnect.Notification.Application.Push;
using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.Notification.Infrastructure.Push;

public sealed class FirebaseMobilePushTransport(IServiceScopeFactory scopes) : IMobilePushTransport, IFcmConnectionTester, IDisposable
{
    private readonly SemaphoreSlim gate = new(1);
    private FirebaseApp? app;
    private string? cacheKey;
    private int disposed;

    private async Task<FirebaseMessaging> Messaging(FcmRuntimeConfiguration configuration, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(configuration.ProjectId)) throw new InvalidOperationException();
        if (app is null || cacheKey != configuration.CacheKey)
        {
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
        }
        return FirebaseMessaging.GetMessaging(app);
    }
    public async Task<PushSendResult> SendAsync(string token, Guid recipientId, PushContent content, TimeSpan remainingLifetime, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var configuration = await scope.ServiceProvider.GetRequiredService<IFcmRuntimeConfigurationSource>().GetRuntimeAsync(ct);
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
        finally { gate.Release(); }
    }
    public async Task<FcmConnectionResult> TestAsync(FcmRuntimeConfiguration configuration, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            var messaging = await Messaging(configuration, ct);
            // validate_only checks permission without delivering to any device or topic.
            await messaging.SendAsync(new Message {Topic = "bizconnect_configuration_validation",
                Notification = new FirebaseAdmin.Messaging.Notification {Title = "BizConnect", Body = "Connection validation"}}, true, ct);
            return new(true, "FCM_CONNECTION_VERIFIED");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { return new(false, "FCM_TEST_TIMEOUT"); }
        catch (FirebaseMessagingException e)
        {
            return new(false, e.ErrorCode is ErrorCode.Unauthenticated or ErrorCode.PermissionDenied
                ? "FCM_AUTHENTICATION_FAILED" : "FCM_TEST_REJECTED");
        }
        catch { return new(false, "FCM_NOT_CONFIGURED_OR_UNAVAILABLE"); }
        finally { gate.Release(); }
    }
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        app?.Delete(); app = null; gate.Dispose();
    }
}
