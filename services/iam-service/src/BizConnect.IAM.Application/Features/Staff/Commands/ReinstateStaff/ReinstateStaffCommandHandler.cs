using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Staff.Commands.ReinstateStaff;

/// <summary>Gives a role again to someone whose authority in this association was revoked or expired.</summary>
/// <remarks>Only former Staff of the same scope qualify (anyone else is "not found"), so an administrator can never pull an
/// unrelated account into the association. Delegation, MFA and the one-active-assignment rule are those of a new grant.</remarks>
public sealed class ReinstateStaffCommandHandler(IAuthorizationStore transactions, IAccountLifecycleStore accounts,
    StaffDelegationValidator delegation, StaffActions staff, TimeProvider clock) : IRequestHandler<ReinstateStaffCommand, AssignmentView>
{
    public Task<AssignmentView> Handle(ReinstateStaffCommand command, CancellationToken ct)
        => transactions.TransactionAsync(async cancel =>
        {
            var (accountId, request) = (command.AccountId, command.Request);
            var target = new Scope(request.TargetScopeType, request.TargetScopeId);
            var role = await delegation.ValidateAsync(staff.Actor, staff.Session, request.RoleId, target, cancel, requirePermissions: true);
            if ((await transactions.AssignmentsAsync(target, accountId, null, null, 1, 1, cancel)).Total == 0)
                throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            var account = await accounts.LockAccountAsync(accountId, cancel) ?? throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            if (account.Status != AccountStatus.ACTIVE) throw new IamException("ACCOUNT_NOT_ELIGIBLE");
            var now = clock.GetUtcNow();
            await ActiveRoleAssignmentPolicy.CheckAsync(transactions, accountId, now, cancel);
            var assignment = RoleActions.NewAssignment(accountId, role.RoleId, target, now, null, RoleGrantSourceType.MANUAL, null, now);
            transactions.Add(assignment);
            staff.Event("RoleAssignmentGranted", "AccountRoleAssignment", assignment.AssignmentId, accountId, role.RoleId, target, assignment.AssignmentId, now);
            return ScopeRules.View(assignment) with { AccountName = account.DisplayName, RoleName = role.Name };
        }, ct);
}
