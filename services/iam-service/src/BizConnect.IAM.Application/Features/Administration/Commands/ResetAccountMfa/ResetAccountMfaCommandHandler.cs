using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Mfa;
using MediatR;

namespace BizConnect.IAM.Application.Features.Administration.Commands.ResetAccountMfa;

/// <summary>Lets an association administrator or business owner who lost both their app and recovery codes back in.</summary>
public sealed class ResetAccountMfaCommandHandler(IAuthorizationStore transactions, IAccountLifecycleStore accounts,
    IAccountAdministrationStore store, IProvisioningLookups lookups, MfaResetActions reset, AdminAccountActions admin,
    TimeProvider clock) : IRequestHandler<ResetAccountMfaCommand, MfaResetResult>
{
    public async Task<MfaResetResult> Handle(ResetAccountMfaCommand command, CancellationToken ct)
    {
        var (id, request) = (command.AccountId, command.Request);
        await admin.RequireAsync("iam.accounts.manage", ct);
        var reason = AccountAdministrationRules.Reason(request.Reason);
        // The signed-in administrator still has a second factor and replaces it in their own settings.
        if (id == admin.Actor) throw new IamException("CANNOT_CHANGE_OWN_ADMIN_STATE", ErrorKind.Conflict);
        var (account, password) = await transactions.TransactionAsync(async cancel =>
        {
            var target = await accounts.LockAccountAsync(id, cancel) ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            ScopeRules.Version(target.Version, request.Version);
            // A platform administrator is recovered by the operator command on the server, not by another account.
            if (await lookups.HoldsSuperAdminAsync(id, cancel)) throw new IamException("SUPER_ADMIN_MFA_RESET_FORBIDDEN", ErrorKind.Conflict);
            var now = clock.GetUtcNow();
            if ((await store.DetailAsync(id, now, cancel))?.IsStaff == true) throw new IamException("STAFF_MFA_RESET_FORBIDDEN", ErrorKind.Conflict);
            var temporary = await reset.ResetAsync(target, now, cancel);
            admin.Event(MfaResetActions.EventType, id, reason, new { mfaEnabled = false }, now);
            return (target, temporary);
        }, ct);
        var sent = await reset.DeliverAsync(account, password, ct);
        var detail = await store.DetailAsync(id, clock.GetUtcNow(), ct) ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
        return new(detail.Account, sent);
    }
}
