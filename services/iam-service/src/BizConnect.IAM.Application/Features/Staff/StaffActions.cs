using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Staff;

/// <summary>Steps the Staff account use cases share: the acting administrator, scope read check, welcome e-mail and events.</summary>
/// <remarks>Association administrators create Staff accounts directly: IAM issues a temporary password, emails it after
/// commit and flags the credential so the first sign-in must replace it (PASSWORD_CHANGE_REQUIRED). Authority is the same
/// as granting the CUSTOM role (live delegation and MFA).</remarks>
public sealed class StaffActions(IAccountLifecycleStore accounts, IScopedAuthorizationService authorization, ICurrentAccount current,
    IStaffWelcomeMessageSender sender)
{
    public sealed record Issued(Account Account, Guid AssignmentId, string RoleName, string CreatorName);

    public Guid Actor => current.IsAuthenticated ? current.AccountId : throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);
    public Guid Session => current.SessionId;

    public async Task<Scope> RequireReadAsync(StaffScopeRequest request, CancellationToken ct)
    {
        var scope = new Scope(request.TargetScopeType, request.TargetScopeId);
        ScopeRules.Validate(scope);
        var decision = await authorization.AuthorizeAsync(Actor, current.SessionId, "iam.role_assignments.read", scope, ct);
        if (!decision.Allowed)
            throw new IamException(decision.Reason == "MFA_REQUIRED" ? "MFA_REQUIRED" : "FORBIDDEN", ErrorKind.Forbidden);
        return scope;
    }

    /// <summary>Sends the temporary password after commit; false when the provider did not accept it.</summary>
    public async Task<bool> DeliverAsync(Issued issued, string password, CancellationToken ct)
    {
        try
        {
            return await sender.SendStaffWelcomeAsync(Guid.NewGuid(), issued.Account.AccountId, issued.Account.Email,
                issued.Account.DisplayName, issued.RoleName, issued.CreatorName, password, ct);
        }
        catch (Exception) { return false; /* Provider exceptions may echo the password; the account stays and can be reissued. */ }
    }

    public void Event(string type, string aggregateType, Guid aggregateId, Guid accountId, Guid roleId, Scope target, Guid assignmentId,
        DateTimeOffset now) => accounts.AddEvent(new OutboxMessage { EventId = Guid.NewGuid(), EventType = type,
            AggregateType = aggregateType, AggregateId = aggregateId, PayloadVersion = 1, OccurredAt = now, Status = OutboxMessageStatus.PENDING,
            Payload = JsonSerializer.SerializeToDocument(new { accountId, actorAccountId = Actor, roleId, targetScopeType = target.Type.ToString(),
                targetScopeId = target.Id, assignmentId, occurredAt = now }) });
}
