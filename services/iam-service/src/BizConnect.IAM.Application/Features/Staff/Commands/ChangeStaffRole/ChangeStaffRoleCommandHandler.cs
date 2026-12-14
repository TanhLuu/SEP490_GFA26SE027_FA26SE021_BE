using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Staff.Commands.ChangeStaffRole;

/// <summary>Moves a Staff member from their current custom role to another one in a single transaction.</summary>
/// <remarks>The new role is checked like a new grant (live delegation and MFA) before anything changes; the old assignment
/// ends at the same instant the new one starts, so the history reads as a role change and any failure keeps the old role.</remarks>
public sealed class ChangeStaffRoleCommandHandler(IAuthorizationStore transactions, IAccountLifecycleStore accounts,
    StaffDelegationValidator delegation, StaffActions staff, TimeProvider clock) : IRequestHandler<ChangeStaffRoleCommand, AssignmentView>
{
    public Task<AssignmentView> Handle(ChangeStaffRoleCommand command, CancellationToken ct)
        => transactions.TransactionAsync(async cancel =>
        {
            var (accountId, request) = (command.AccountId, command.Request);
            var target = new Scope(request.TargetScopeType, request.TargetScopeId);
            var role = await delegation.ValidateAsync(staff.Actor, staff.Session, request.RoleId, target, cancel, requirePermissions: true);
            var active = await transactions.ActiveAssignmentAsync(accountId, cancel);
            // Unknown accounts and Staff of another scope are indistinguishable from "not found".
            if (active is null || active.TargetScopeType != target.Type || active.TargetScopeId != target.Id)
                throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            var current = await transactions.AssignmentAsync(active.AssignmentId, cancel) ?? throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            // The Association Admin's own system role is not a Staff role and is never changed here.
            if ((await transactions.RoleAsync(current.RoleId, cancel))?.RoleType != RoleType.CUSTOM)
                throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            // A replacement assignment starts at version zero, just like the original.
            if (current.AssignmentId != request.AssignmentId)
                throw new IamException("CONCURRENCY_CONFLICT", ErrorKind.Conflict);
            ScopeRules.Version(current.Version, request.Version);
            if (current.RoleId == role.RoleId) throw new IamException("STAFF_ROLE_UNCHANGED", ErrorKind.Conflict);
            var account = await accounts.LockAccountAsync(accountId, cancel) ?? throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            if (account.Status != AccountStatus.ACTIVE) throw new IamException("ACCOUNT_NOT_ELIGIBLE");
            var now = clock.GetUtcNow();
            current.Status = RoleAssignmentStatus.REVOKED; current.RevokedAt = now; current.RevokedByAccountId = staff.Actor;
            current.RevokeReason = RoleActions.Reason($"Đổi sang vai trò {role.Name}");
            await transactions.FlushAsync(cancel);
            await ActiveRoleAssignmentPolicy.CheckAsync(transactions, accountId, now, cancel);
            var assignment = RoleActions.NewAssignment(accountId, role.RoleId, target, now, null, RoleGrantSourceType.MANUAL, null, now);
            transactions.Add(assignment);
            staff.Event("RoleAssignmentRevoked", "AccountRoleAssignment", current.AssignmentId, accountId, current.RoleId, target, current.AssignmentId, now);
            staff.Event("RoleAssignmentGranted", "AccountRoleAssignment", assignment.AssignmentId, accountId, role.RoleId, target, assignment.AssignmentId, now);
            return ScopeRules.View(assignment) with { AccountName = account.DisplayName, RoleName = role.Name };
        }, ct);
}
