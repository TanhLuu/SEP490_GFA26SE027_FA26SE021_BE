using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Administration;

/// <summary>Platform-authorized account transitions with version checks and last-admin protection.</summary>
/// <remarks>Status, security stamp, session/refresh revocation and audit Outbox effects commit atomically. Self-disabling
/// and removal of the final effective Super Admin are rejected inside the shared RBAC transaction.</remarks>
public sealed class AccountAdministrationService(IAuthorizationStore transactions, IAccountAdministrationStore store,
    IAccountLifecycleStore accounts, IScopedAuthorizationService authorization, ILastSuperAdminGuard lastAdmin,
    ICurrentAccount current, TimeProvider clock)
{
    private Guid Actor => current.IsAuthenticated ? current.AccountId : throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);
    private async Task RequireAsync(string permission, CancellationToken ct)
    {
        var decision = await authorization.AuthorizeAsync(Actor, current.SessionId, permission, new(ScopeType.PLATFORM, null), ct);
        if (!decision.Allowed) throw new IamException(decision.Reason == "MFA_REQUIRED" ? "MFA_REQUIRED" : "FORBIDDEN", ErrorKind.Forbidden);
    }
    public async Task<Page<AdminAccountView>> ListAsync(string? search = null, AccountStatus? status = null, AccountCreationSource? source = null, bool? verified = null, int page = 1, int size = 20, CancellationToken ct = default)
    {
        await RequireAsync("iam.accounts.read", ct); ScopeRules.Pagination(page, size);
        if (search?.Length > 320 || (status.HasValue && !Enum.IsDefined(status.Value)) || (source.HasValue && !Enum.IsDefined(source.Value))) throw new IamException("INVALID_ACCOUNT_FILTER");
        return await store.ListAsync(string.IsNullOrWhiteSpace(search) ? null : search.Trim().ToLowerInvariant(), status, source, verified, page, size, clock.GetUtcNow(), ct);
    }
    public async Task<AdminAccountDetail> GetAsync(Guid id, CancellationToken ct = default)
    {
        await RequireAsync("iam.accounts.read", ct);
        return await store.DetailAsync(id, clock.GetUtcNow(), ct) ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
    }
    public Task<AdminAccountView> ChangeStateAsync(Guid id, string action, AdminActionRequest request, CancellationToken ct = default) => transactions.TransactionAsync(async cancel =>
    {
        await RequireAsync("iam.accounts.manage", cancel);
        // Locking or unlocking a person never changes the company or association they act for.
        var reason = AccountAdministrationRules.Reason(request.Reason);
        var account = await accounts.LockAccountAsync(id, cancel) ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
        ScopeRules.Version(account.Version, request.Version);
        var next = AccountAdministrationRules.Transition(account.Status, action, account.EmailVerifiedAt != null); var now = clock.GetUtcNow();
        if (next != AccountStatus.ACTIVE)
        {
            await lastAdmin.EnsureCanDisableAsync(id, now, cancel);
            if (id == Actor) throw new IamException("CANNOT_CHANGE_OWN_ADMIN_STATE", ErrorKind.Conflict);
        }
        var state = await accounts.SecurityAsync(id, cancel) ?? throw new IamException("ACCOUNT_NOT_ELIGIBLE");
        var previous = account.Status;
        account.Status = next; account.StatusChangedAt = account.UpdatedAt = now;
        account.StatusReason = reason; account.StatusChangedByAccountId = Actor;
        state.SecurityStamp = Guid.NewGuid(); state.UpdatedAt = now;
        if (next == AccountStatus.ACTIVE) { state.FailedLoginCount = 0; state.LockedUntil = null; }
        await accounts.RevokeSessionsAsync(id, "ADMIN_" + action.ToUpperInvariant(), now, cancel);
        var eventType = action switch { "suspend" => "AccountSuspended", "reactivate" => "AccountReactivated", _ => "AccountDeactivated" };
        Event(eventType, id, reason, new { action = "ADMIN_" + action.ToUpperInvariant(), previousStatus = previous.ToString(), status = next.ToString() }, now);
        // The read projection cannot see the pending tracked status until commit. Construct safe result from tracked entity.
        var detail = await store.DetailAsync(id, now, cancel);
        return new AdminAccountView(id, account.Email, account.DisplayName, account.Phone, next.ToString(), account.EmailVerifiedAt != null,
            account.CreationSource.ToString(), account.CreatedAt, now, account.Version + 1, state.LastSuccessfulLoginAt, detail?.Account.MfaEnabled ?? false, 0,
            reason, now, (await accounts.FindAccountAsync(Actor, cancel))?.DisplayName);
    }, ct);
    public Task<ForceRevokeResult> ForceRevokeAsync(Guid id, AdminActionRequest request, CancellationToken ct = default) => transactions.TransactionAsync(async cancel =>
    {
        await RequireAsync("iam.sessions.force_revoke", cancel); var reason = AccountAdministrationRules.Reason(request.Reason);
        _ = await accounts.LockAccountAsync(id, cancel) ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
        var now = clock.GetUtcNow(); var count = await store.ActiveSessionsAsync(id, now, cancel);
        await accounts.RevokeSessionsAsync(id, "ADMIN_FORCE_REVOKE", now, cancel);
        Event("AccountSessionsForceRevoked", id, reason, new { revokedSessionCount = count }, now);
        return new ForceRevokeResult(id, count, now);
    }, ct);
    private void Event(string type, Guid target, string reason, object change, DateTimeOffset now) => accounts.AddEvent(new OutboxMessage
    {
        EventId = Guid.NewGuid(), EventType = type, AggregateType = "Account", AggregateId = target, PayloadVersion = 1, OccurredAt = now, Status = OutboxMessageStatus.PENDING,
        Payload = JsonSerializer.SerializeToDocument(new { actorAccountId = Actor, targetAccountId = target, action = type, reason, change, occurredAt = now })
    });
}
