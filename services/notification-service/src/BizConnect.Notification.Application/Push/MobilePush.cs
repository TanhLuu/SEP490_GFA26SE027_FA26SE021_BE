using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.InApp;

namespace BizConnect.Notification.Application.Push;

public sealed class FcmOptions
{
    public const string Section = "Push:Fcm";
    public const string EventType = "NotificationAndroidPushRequested";
    public bool Enabled { get; set; }
    public string? ProjectId { get; set; }
    public int MessageLifetimeMinutes { get; set; } = 1440;
    public int MaxAttempts { get; set; } = 8;
    public TimeSpan Lifetime => TimeSpan.FromMinutes(Math.Clamp(MessageLifetimeMinutes, 1, 1440));
    public int AttemptLimit => Math.Clamp(MaxAttempts, 1, 12);
}

public sealed record RegisterPushDeviceRequest(string InstallationId, Guid? PreviousDeviceId = null)
{
    public override string ToString() => "RegisterPushDeviceRequest([REDACTED])";
}
public sealed record PushDeviceRegistration(Guid DeviceId);
public interface IMobilePushDeviceStore
{
    Task<PushDeviceRegistration> RegisterAsync(Guid account, RegisterPushDeviceRequest request, CancellationToken ct);
    Task RevokeAsync(Guid account, Guid? device, CancellationToken ct);
}
public enum PushSendStatus { Sent, InvalidToken, Retry, Rejected }
public sealed record PushSendResult(PushSendStatus Status, string? Code = null);
public interface IMobilePushTransport
{
    Task<PushSendResult> SendAsync(string token, Guid recipientId, TimeSpan remainingLifetime, CancellationToken ct);
}
public static class MobilePushRules
{
    public static void Validate(Guid account, RegisterPushDeviceRequest request)
    {
        if (account == Guid.Empty || request.PreviousDeviceId == Guid.Empty || request.InstallationId is not {Length: >= 20 and <= 200} ||
            request.InstallationId.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ':' and not '_' and not '-' and not '.'))
            throw new AdminFault(400, "INVALID_PUSH_DEVICE");
    }
    public static bool Eligible(Guid deviceAccount, Guid recipientAccount, bool activeAndroid, bool unread,
        bool optedOut, DateTimeOffset lastSeen, DateTimeOffset now) =>
        deviceAccount != Guid.Empty && deviceAccount == recipientAccount && activeAndroid && unread && !optedOut && lastSeen.AddDays(90) >= now;
}
