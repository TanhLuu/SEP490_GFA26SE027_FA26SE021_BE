using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Administration;

/// <summary>Platform permission check and audit event shared by the Super Admin account use cases.</summary>
public sealed class AdminAccountActions(IAccountLifecycleStore accounts, IScopedAuthorizationService authorization, ICurrentAccount current)
{
    public Guid Actor => current.IsAuthenticated ? current.AccountId : throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);

    public async Task RequireAsync(string permission, CancellationToken ct)
    {
        var decision = await authorization.AuthorizeAsync(Actor, current.SessionId, permission, new(ScopeType.PLATFORM, null), ct);
        if (!decision.Allowed) throw new IamException(decision.Reason == "MFA_REQUIRED" ? "MFA_REQUIRED" : "FORBIDDEN", ErrorKind.Forbidden);
    }

    public void Event(string type, Guid target, string reason, object change, DateTimeOffset now) => accounts.AddEvent(new OutboxMessage
    {
        EventId = Guid.NewGuid(), EventType = type, AggregateType = "Account", AggregateId = target, PayloadVersion = 1, OccurredAt = now, Status = OutboxMessageStatus.PENDING,
        Payload = JsonSerializer.SerializeToDocument(new { actorAccountId = Actor, targetAccountId = target, action = type, reason, change, occurredAt = now })
    });
}
