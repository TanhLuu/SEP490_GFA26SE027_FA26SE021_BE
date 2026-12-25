using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Mfa;
using MediatR;

namespace BizConnect.IAM.Application.Features.Staff.Commands.ResetStaffMfa;

/// <summary>The association administrator lets their own Staff member back in after a lost authenticator app and recovery codes.</summary>
public sealed class ResetStaffMfaCommandHandler(IAuthorizationStore transactions, IAccountLifecycleStore accounts,
    StaffDelegationValidator delegation, StaffActions staff, MfaResetActions reset, TimeProvider clock)
    : IRequestHandler<ResetStaffMfaCommand, StaffAccountResult>
{
    public async Task<StaffAccountResult> Handle(ResetStaffMfaCommand command, CancellationToken ct)
    {
        var (accountId, request) = (command.AccountId, command.Request);
        var target = new Scope(request.TargetScopeType, request.TargetScopeId);
        var reason = AccountAdministrationRules.Reason(request.Reason);
        var (account, assignmentId, password) = await transactions.TransactionAsync(async cancel =>
        {
            var assignment = await transactions.ActiveAssignmentAsync(accountId, cancel);
            // Unknown accounts and Staff of another scope are indistinguishable from "not found".
            if (assignment is null || assignment.TargetScopeType != target.Type || assignment.TargetScopeId != target.Id)
                throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            // Only CUSTOM roles pass, so an association administrator is never reset here, not even by themselves.
            var role = await delegation.ValidateAsync(staff.Actor, staff.Session, assignment.RoleId, target, cancel);
            var locked = await accounts.LockAccountAsync(accountId, cancel) ?? throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            var now = clock.GetUtcNow();
            var temporary = await reset.ResetAsync(locked, now, cancel);
            staff.Event(MfaResetActions.EventType, "Account", accountId, accountId, role.RoleId, target, assignment.AssignmentId, now, reason);
            return (locked, assignment.AssignmentId, temporary);
        }, ct);
        return new(accountId, assignmentId, await reset.DeliverAsync(account, password, ct));
    }
}
