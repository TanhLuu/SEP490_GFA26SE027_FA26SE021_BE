using BizConnect.Notification.Application.Administration;

namespace BizConnect.Notification.Application.Push;

public sealed class FcmOptions
{
    public const string Section = "Push:Fcm";
    public const string EventType = "NotificationAndroidPushRequested";
    public bool Enabled { get; set; }
    public string? ProjectId { get; set; }
    /// <summary>Service account JSON file; empty uses GOOGLE_APPLICATION_CREDENTIALS. Keep it outside the repository.</summary>
    public string? CredentialsPath { get; set; }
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
/// <summary>What the Android notification shows: the in-app notification's own wording and its channel.</summary>
public sealed record PushContent(string Title, string Body, string ChannelId);
public interface IMobilePushTransport
{
    Task<PushSendResult> SendAsync(string token, Guid recipientId, PushContent content, TimeSpan remainingLifetime, CancellationToken ct);
}
/// <summary>Android channels, one per kind of notification, so people can mute a kind in system settings.
/// The mobile app creates the same ids; "bizconnect_activity" stays the general channel older builds know.</summary>
public static class PushChannels
{
    public const string Messages = "bizconnect_messages";
    public const string Connections = "bizconnect_connections";
    public const string Meetings = "bizconnect_meetings";
    public const string Membership = "bizconnect_membership";
    public const string Community = "bizconnect_community";
    public const string General = "bizconnect_activity";
}
public static class MobilePushRules
{
    public static void Validate(Guid account, RegisterPushDeviceRequest request)
    {
        if (account == Guid.Empty || request.PreviousDeviceId == Guid.Empty || request.InstallationId is not {Length: >= 20 and <= 200} ||
            request.InstallationId.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ':' and not '_' and not '-' and not '.'))
            throw new AdminFault(400, "INVALID_PUSH_DEVICE");
    }
    public const string FallbackTitle = "BizConnect";
    public const string FallbackBody = "Bạn có thông báo mới. Mở ứng dụng để xem.";

    public static string ChannelFor(string? topicCode) => topicCode switch
    {
        "B2B_MESSAGE" => PushChannels.Messages,
        "B2B_CONNECTION_UPDATED" or "B2B_INTRODUCTION" => PushChannels.Connections,
        "B2B_MEETING_UPDATED" => PushChannels.Meetings,
        { } code when code.StartsWith("MEMBERSHIP_", StringComparison.Ordinal) => PushChannels.Membership,
        "EVENT_PUBLISHED" or "EVENT_REGISTRATION_UPDATED" or "VOTING_OPENED" or "VOTING_RESULTS_PUBLISHED"
            or "SURVEY_OPENED" or "ARTICLE_PUBLISHED" => PushChannels.Community,
        _ => PushChannels.General,
    };

    /// <summary>The push repeats the in-app wording, which producers already write without private business detail.</summary>
    public static PushContent Content(string? topicCode, string? title, string? body) => new(
        Clip(title, 100) ?? FallbackTitle,
        Clip(body, 240) ?? FallbackBody,
        ChannelFor(topicCode));

    private static string? Clip(string? value, int max)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        return text.Length <= max ? text : text[..(max - 1)].TrimEnd() + "…";
    }

    public static bool Eligible(Guid deviceAccount, Guid recipientAccount, bool activeAndroid, bool unread,
        bool optedOut, DateTimeOffset lastSeen, DateTimeOffset now) =>
        deviceAccount != Guid.Empty && deviceAccount == recipientAccount && activeAndroid && unread && !optedOut && lastSeen.AddDays(90) >= now;
}
