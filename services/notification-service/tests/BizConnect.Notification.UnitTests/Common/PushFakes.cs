using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.Notification.Application.Features.MobilePush;

namespace BizConnect.Notification.UnitTests.Common;

/// <summary>Server Firebase settings as the handlers see them.</summary>
public sealed class FakeFcmConfiguration : IFcmRuntimeConfigurationSource
{
    public bool Enabled { get; set; } = true;
    public string? ProjectId { get; set; } = "bizconnect-prod";

    public Task<FcmState> GetStateAsync(CancellationToken ct) => Task.FromResult(new FcmState(Enabled, ProjectId));
    public Task<FcmRuntimeConfiguration> GetRuntimeAsync(CancellationToken ct) => throw new NotSupportedException();
}

/// <summary>Device registrations and revocations per account.</summary>
public sealed class FakePushDeviceStore : IMobilePushDeviceStore
{
    public List<(Guid AccountId, RegisterPushDeviceRequest Request, Guid DeviceId)> Registered { get; } = [];
    public List<(Guid AccountId, Guid? DeviceId)> Revoked { get; } = [];

    public Task<PushDeviceRegistration> RegisterAsync(Guid account, Guid? session, RegisterPushDeviceRequest request, CancellationToken ct)
    {
        var id = request.PreviousDeviceId ?? Guid.NewGuid();
        Registered.Add((account, request, id));
        return Task.FromResult(new PushDeviceRegistration(id));
    }

    public Task RevokeAsync(Guid account, Guid? device, CancellationToken ct) { Revoked.Add((account, device)); return Task.CompletedTask; }
    public Task<int> RevokeSignedOutAsync(SignedInAccount account, DateTimeOffset readAt, CancellationToken ct) => Task.FromResult(0);
}

/// <summary>One claimed push job. The test sets what the job points at and reads back how it was settled.</summary>
public sealed class FakePushLease : IMobilePushLease
{
    public DateTimeOffset OccurredAt { get; set; } = TestData.T0;
    public MobilePushTarget? Target { get; set; }
    public bool MalformedPayload { get; set; }
    public bool KeyUnavailable { get; set; }
    public string Token { get; set; } = "fcm-token";

    public string? CompletedWith { get; private set; }
    public bool Completed { get; private set; }
    public (string Code, bool Final)? FailedWith { get; private set; }
    public bool DeviceInvalidated { get; private set; }
    public bool Saved { get; private set; }
    public bool Disposed { get; private set; }

    public Task<MobilePushTarget> LoadTargetAsync(string? defaultProjectId, CancellationToken ct)
    {
        if (MalformedPayload) throw new JsonException("payload");
        return Task.FromResult(Target ?? throw new InvalidOperationException("Set Target first."));
    }

    public string DeviceToken() => KeyUnavailable ? throw new CryptographicException("key") : Token;
    public void MarkDeviceInvalid() => DeviceInvalidated = true;
    public void Complete(string? skippedReason, DateTimeOffset now) { Completed = true; CompletedWith = skippedReason; }
    public void Fail(string code, bool final = false) => FailedWith = (code, final);
    public Task SaveAsync(CancellationToken ct) { Saved = true; return Task.CompletedTask; }
    public ValueTask DisposeAsync() { Disposed = true; return ValueTask.CompletedTask; }
}

/// <summary>Hands out at most one lease.</summary>
public sealed class FakePushQueue : IMobilePushQueue
{
    public FakePushLease? Next { get; set; }
    public int Claims { get; private set; }

    public Task<IMobilePushLease?> ClaimNextAsync(int attemptLimit, DateTimeOffset now, CancellationToken ct)
    {
        Claims++;
        return Task.FromResult<IMobilePushLease?>(Next);
    }
}

/// <summary>Firebase double: returns a chosen outcome and records what would be shown on the phone.</summary>
public sealed class FakePushTransport : IMobilePushTransport
{
    public PushSendResult Result { get; set; } = new(PushSendStatus.Sent);
    public List<(string Token, Guid RecipientId, PushContent Content)> Sent { get; } = [];

    public Task<PushSendResult> SendAsync(string token, Guid recipientId, PushContent content, TimeSpan remainingLifetime, CancellationToken ct)
    {
        Sent.Add((token, recipientId, content));
        return Task.FromResult(Result);
    }
}
