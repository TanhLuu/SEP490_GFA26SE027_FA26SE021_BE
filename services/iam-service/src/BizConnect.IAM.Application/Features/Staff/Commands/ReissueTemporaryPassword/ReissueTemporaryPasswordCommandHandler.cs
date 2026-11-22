using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Staff.Commands.ReissueTemporaryPassword;

/// <summary>Issues a new temporary password, only while the Staff member has never set their own, so an administrator
/// cannot take over an account that is in use.</summary>
public sealed class ReissueTemporaryPasswordCommandHandler(IAuthorizationStore transactions, IAccountLifecycleStore accounts,
    StaffDelegationValidator delegation, StaffActions staff, IPasswordHasher passwords, PasswordPolicy policy, TimeProvider clock)
    : IRequestHandler<ReissueTemporaryPasswordCommand, StaffAccountResult>
{
    public async Task<StaffAccountResult> Handle(ReissueTemporaryPasswordCommand command, CancellationToken ct)
    {
        var accountId = command.AccountId;
        var target = new Scope(command.Request.TargetScopeType, command.Request.TargetScopeId);
        var password = TemporaryPassword.Generate(policy);
        var hash = passwords.HashPassword(password);
        var issued = await transactions.TransactionAsync(async cancel =>
        {
            var assignment = await transactions.ActiveAssignmentAsync(accountId, cancel);
            // Unknown accounts and Staff of another scope are indistinguishable from "not found".
            if (assignment is null || assignment.TargetScopeType != target.Type || assignment.TargetScopeId != target.Id)
                throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            var role = await delegation.ValidateAsync(staff.Actor, staff.Session, assignment.RoleId, target, cancel);
            var account = await accounts.LockAccountAsync(accountId, cancel) ?? throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            var credential = await accounts.CredentialAsync(accountId, cancel);
            var state = await accounts.SecurityAsync(accountId, cancel);
            if (account.Status != AccountStatus.ACTIVE || credential is null || state is null)
                throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            if (!credential.MustChangePassword) throw new IamException("STAFF_ALREADY_ACTIVATED", ErrorKind.Conflict);
            var creator = await accounts.FindAccountAsync(staff.Actor, cancel) ?? throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);
            var now = clock.GetUtcNow();
            credential.PasswordHash = hash; credential.Algorithm = passwords.Algorithm; credential.PasswordChangedAt = now;
            credential.CredentialVersion = checked(credential.CredentialVersion + 1);
            state.SecurityStamp = Guid.NewGuid(); state.UpdatedAt = account.UpdatedAt = now;
            await accounts.RevokeSessionsAsync(accountId, now, cancel);
            staff.Event("StaffTemporaryPasswordReissued", "Account", accountId, accountId, role.RoleId, target, assignment.AssignmentId, now);
            return new StaffActions.Issued(account, assignment.AssignmentId, role.Name, creator.DisplayName);
        }, ct);
        return new(accountId, issued.AssignmentId, await staff.DeliverAsync(issued, password, ct));
    }
}
