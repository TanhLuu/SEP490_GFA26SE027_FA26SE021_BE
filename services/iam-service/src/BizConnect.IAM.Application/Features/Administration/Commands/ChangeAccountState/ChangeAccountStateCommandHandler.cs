using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Administration.Commands.ChangeAccountState;

/// <summary>Suspends, reactivates or deactivates an account with a version check and last-admin protection.</summary>
/// <remarks>Status, security stamp, session/refresh revocation and audit Outbox effects commit atomically. Self-disabling
/// and removal of the final effective Super Admin are rejected inside the shared RBAC transaction.</remarks>
public sealed class ChangeAccountStateCommandHandler(IAuthorizationStore transactions, IAccountAdministrationStore store,
    IAccountLifecycleStore accounts, ILastSuperAdminGuard lastAdmin, AdminAccountActions admin, TimeProvider clock)
    : IRequestHandler<ChangeAccountStateCommand, AdminAccountView>
{
    public Task<AdminAccountView> Handle(ChangeAccountStateCommand command, CancellationToken ct) => transactions.TransactionAsync(async cancel =>
    {
        var (id, action, request) = (command.AccountId, command.Action, command.Request);
        await admin.RequireAsync("iam.accounts.manage", cancel);
        // Locking or unlocking a person never changes the company or association they act for.
        var reason = AccountAdministrationRules.Reason(request.Reason);
        var account = await accounts.LockAccountAsync(id, cancel) ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
        ScopeRules.Version(account.Version, request.Version);
        var next = AccountAdministrationRules.Transition(account.Status, action, account.EmailVerifiedAt != null); var now = clock.GetUtcNow();
        if (next != AccountStatus.ACTIVE)
        {
            await lastAdmin.EnsureCanDisableAsync(id, now, cancel);
            if (id == admin.Actor) throw new IamException("CANNOT_CHANGE_OWN_ADMIN_STATE", ErrorKind.Conflict);
        }
        var state = await accounts.SecurityAsync(id, cancel) ?? throw new IamException("ACCOUNT_NOT_ELIGIBLE");
        var previous = account.Status;
        account.Status = next; account.StatusChangedAt = account.UpdatedAt = now;
        account.StatusReason = reason; account.StatusChangedByAccountId = admin.Actor;
        state.SecurityStamp = Guid.NewGuid(); state.UpdatedAt = now;
        if (next == AccountStatus.ACTIVE) { state.FailedLoginCount = 0; state.LockedUntil = null; }
        await accounts.RevokeSessionsAsync(id, now, cancel);
        var eventType = action switch { "suspend" => "AccountSuspended", "reactivate" => "AccountReactivated", _ => "AccountDeactivated" };
        admin.Event(eventType, id, reason, new { action = "ADMIN_" + action.ToUpperInvariant(), previousStatus = previous.ToString(), status = next.ToString() }, now);
        // The read projection cannot see the pending tracked status until commit. Construct safe result from tracked entity.
        var detail = await store.DetailAsync(id, now, cancel);
        return new AdminAccountView(id, account.Email, account.DisplayName, account.Phone, next.ToString(), account.EmailVerifiedAt != null,
            account.CreationSource.ToString(), account.CreatedAt, now, account.Version + 1, state.LastSuccessfulLoginAt, detail?.Account.MfaEnabled ?? false, 0,
            reason, now, (await accounts.FindAccountAsync(admin.Actor, cancel))?.DisplayName);
    }, ct);
}
