using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Staff.Commands.UpdateStaffEmail;

/// <summary>Corrects the e-mail of a Staff account that is still on its first temporary password, and sends a new one there.</summary>
/// <remarks>Once the owner has set their own password the account is theirs and the administrator cannot move it. The old
/// temporary password, sessions and security stamp are replaced, so whoever received the mistaken e-mail cannot sign in.</remarks>
public sealed class UpdateStaffEmailCommandHandler(IAuthorizationStore transactions, IAccountLifecycleStore accounts,
    StaffDelegationValidator delegation, StaffActions staff, IMfaStore factors, IPasswordHasher passwords, PasswordPolicy policy, TimeProvider clock)
    : IRequestHandler<UpdateStaffEmailCommand, StaffAccountResult>
{
    public async Task<StaffAccountResult> Handle(UpdateStaffEmailCommand command, CancellationToken ct)
    {
        var (accountId, request) = (command.AccountId, command.Request);
        var target = new Scope(request.TargetScopeType, request.TargetScopeId);
        var email = AccountValidation.Email(request.Email);
        var password = TemporaryPassword.Generate(policy);
        var hash = passwords.HashPassword(password);
        var issued = await transactions.TransactionAsync(async cancel =>
        {
            var assignment = await transactions.ActiveAssignmentAsync(accountId, cancel);
            if (assignment is null || assignment.TargetScopeType != target.Type || assignment.TargetScopeId != target.Id)
                throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            var role = await delegation.ValidateAsync(staff.Actor, staff.Session, assignment.RoleId, target, cancel);
            var account = await accounts.LockAccountAsync(accountId, cancel) ?? throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            var credential = await accounts.CredentialAsync(accountId, cancel);
            var state = await accounts.SecurityAsync(accountId, cancel);
            if (account.Status != AccountStatus.ACTIVE || credential is null || state is null)
                throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            // An MFA reset also leaves a temporary password, but that account already belongs to its holder.
            if (!credential.MustChangePassword || await factors.EverEnrolledAsync(accountId, cancel)) throw new IamException("STAFF_ALREADY_ACTIVATED", ErrorKind.Conflict);
            if (string.Equals(account.Email, email, StringComparison.OrdinalIgnoreCase)) throw new IamException("STAFF_EMAIL_UNCHANGED", ErrorKind.Conflict);
            if (await accounts.FindByEmailAsync(email, cancel) is not null) throw new IamException("EMAIL_ALREADY_REGISTERED", ErrorKind.Conflict);
            var creator = await accounts.FindAccountAsync(staff.Actor, cancel) ?? throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);
            var now = clock.GetUtcNow();
            account.Email = email;
            credential.PasswordHash = hash; credential.Algorithm = passwords.Algorithm; credential.PasswordChangedAt = now;
            credential.CredentialVersion = checked(credential.CredentialVersion + 1);
            state.SecurityStamp = Guid.NewGuid(); state.UpdatedAt = account.UpdatedAt = now;
            await accounts.RevokeSessionsAsync(accountId, now, cancel);
            staff.Event("StaffEmailCorrected", "Account", accountId, accountId, role.RoleId, target, assignment.AssignmentId, now);
            return new StaffActions.Issued(account, assignment.AssignmentId, role.Name, creator.DisplayName);
        }, ct);
        return new(accountId, issued.AssignmentId, await staff.DeliverAsync(issued, password, ct));
    }
}
