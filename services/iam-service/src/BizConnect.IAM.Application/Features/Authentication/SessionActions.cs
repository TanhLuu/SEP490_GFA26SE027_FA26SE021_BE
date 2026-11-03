using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Authentication;

/// <summary>Session steps the login, refresh and revocation use cases share; credentials never enter event payloads.</summary>
public sealed class SessionActions(IAccountLifecycleStore accounts, IAuthenticationStore store, TimeProvider clock)
{
    public static IamException InvalidLogin() => new("INVALID_CREDENTIALS", ErrorKind.Unauthorized);
    public static IamException InvalidRefresh() => new("INVALID_REFRESH_TOKEN", ErrorKind.Unauthorized);
    public static DateTimeOffset Min(DateTimeOffset a, DateTimeOffset b) => a < b ? a : b;

    /// <summary>Revokes one session, one device or every session of the account; repeating it changes nothing.</summary>
    public Task RevokeAsync(Guid accountId, Guid? sessionId, Guid? deviceId, string reason, CancellationToken ct)
        => accounts.TransactionAsync(async cancel =>
        {
            if (await accounts.LockAccountAsync(accountId, cancel) is null) throw new IamException("RESOURCE_NOT_FOUND", ErrorKind.NotFound);
            var now = clock.GetUtcNow();
            if (sessionId is { } sid)
            {
                var session = await store.SessionAsync(accountId, sid, cancel) ?? throw new IamException("RESOURCE_NOT_FOUND", ErrorKind.NotFound);
                if (session.RevokedAt is not null) return true;
            }
            if (deviceId is { } did)
            {
                var device = await store.DeviceAsync(accountId, did, cancel) ?? throw new IamException("RESOURCE_NOT_FOUND", ErrorKind.NotFound);
                if (device.RevokedAt is not null) return true;
                device.RevokedAt = now;
            }
            await store.RevokeAsync(accountId, sessionId, deviceId, now, cancel);
            Event(deviceId is not null ? "DeviceRevoked" : sessionId is null ? "AllSessionsRevoked" : "SessionRevoked",
                accountId, sessionId, deviceId, reason, now);
            return true;
        }, ct);

    public void Event(string type, Guid accountId, Guid? sessionId, Guid? deviceId, string reason, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        accounts.AddEvent(new OutboxMessage { EventId = id, EventType = type, AggregateType = "Account",
            AggregateId = accountId, PayloadVersion = 1, OccurredAt = now, Status = OutboxMessageStatus.PENDING,
            Payload = JsonSerializer.SerializeToDocument(new { eventId = id, accountId, sessionId, deviceId, reason, occurredAt = now, eventVersion = 1 }) });
    }
}
