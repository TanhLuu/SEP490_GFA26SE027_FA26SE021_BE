namespace BizConnect.Notification.Application.Features.MobilePush;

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
/// <summary>The sessions of one account that IAM has not revoked.</summary>
public sealed record SignedInAccount(Guid AccountId, IReadOnlyCollection<Guid> SessionIds);
public interface IMobilePushDeviceStore
{
    Task<PushDeviceRegistration> RegisterAsync(Guid account, Guid? session, RegisterPushDeviceRequest request, CancellationToken ct);
    Task RevokeAsync(Guid account, Guid? device, CancellationToken ct);
    /// <summary>Revokes the account's phones registered before <paramref name="readAt"/> from a session not listed as signed in.</summary>
    Task<int> RevokeSignedOutAsync(SignedInAccount account, DateTimeOffset readAt, CancellationToken ct);
}
public enum PushSendStatus { Sent, InvalidToken, Retry, Rejected }
public sealed record PushSendResult(PushSendStatus Status, string? Code = null);
/// <summary>What the Android notification shows: the in-app notification's own wording and its channel.</summary>
public sealed record PushContent(string Title, string Body, string ChannelId);
public interface IMobilePushTransport
{
    Task<PushSendResult> SendAsync(string token, Guid recipientId, PushContent content, TimeSpan remainingLifetime, CancellationToken ct);
}

/// <summary>Firebase is configured only on the server (Push:Fcm and a service account file); it is not stored in the
/// database or edited from the web.</summary>
public sealed record FcmState(bool Enabled, string? ProjectId);

public sealed record FcmCredentialMaterial(string ProjectId, string ClientEmail, string PrivateKey)
{
    public override string ToString() => "FcmCredentialMaterial([REDACTED])";
}
public sealed record FcmRuntimeConfiguration(bool Enabled, string ProjectId, string CacheKey, FcmCredentialMaterial? Credential)
{
    public override string ToString() => "FcmRuntimeConfiguration([REDACTED])";
}
public interface IFcmRuntimeConfigurationSource
{
    Task<FcmState> GetStateAsync(CancellationToken ct);
    Task<FcmRuntimeConfiguration> GetRuntimeAsync(CancellationToken ct);
}

/// <summary>What a push job points at, read under the job's lock. Null parts no longer exist.</summary>
public sealed record MobilePushTarget(string? ProjectId, Guid RecipientId, PushDeviceState? Device, PushNotificationState? Notification);
public sealed record PushDeviceState(Guid AccountId, bool ActiveAndroid, DateTimeOffset LastSeenAt);
public sealed record PushNotificationState(Guid AccountId, bool Unread, string? TopicCode, string? Title, string? Body);

/// <summary>One claimed push job, locked with its device until <see cref="SaveAsync"/> commits or disposal rolls back.</summary>
public interface IMobilePushLease : IAsyncDisposable
{
    DateTimeOffset OccurredAt { get; }
    /// <summary>Jobs written before project tagging use <paramref name="defaultProjectId"/>. Throws JsonException when the payload is malformed.</summary>
    Task<MobilePushTarget> LoadTargetAsync(string? defaultProjectId, CancellationToken ct);
    /// <summary>The device's FCM token; throws CryptographicException when the protection key is unavailable.</summary>
    string DeviceToken();
    void MarkDeviceInvalid();
    void Complete(string? skippedReason, DateTimeOffset now);
    /// <summary>Records a failed attempt; a final failure is never retried.</summary>
    void Fail(string code, bool final = false);
    Task SaveAsync(CancellationToken ct);
}

public interface IMobilePushQueue
{
    /// <summary>Claims the next pending push job, or a failed one whose backoff has elapsed; null when none is due.</summary>
    Task<IMobilePushLease?> ClaimNextAsync(int attemptLimit, DateTimeOffset now, CancellationToken ct);
}
