using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Staff.Commands.CreateStaffAccount;

/// <summary>Creates a Staff account with a temporary password and one custom role in the association.</summary>
public sealed class CreateStaffAccountCommandHandler(IAuthorizationStore transactions, IAccountLifecycleStore accounts,
    StaffDelegationValidator delegation, StaffActions staff, IPasswordHasher passwords, PasswordPolicy policy, TimeProvider clock)
    : IRequestHandler<CreateStaffAccountCommand, StaffAccountResult>
{
    public async Task<StaffAccountResult> Handle(CreateStaffAccountCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var email = AccountValidation.Email(request.Email);
        var profile = AccountValidation.Profile(request.DisplayName, request.Phone);
        var target = new Scope(request.TargetScopeType, request.TargetScopeId);
        var password = TemporaryPassword.Generate(policy);
        var hash = passwords.HashPassword(password);
        var created = await transactions.TransactionAsync(async cancel =>
        {
            var role = await delegation.ValidateAsync(staff.Actor, staff.Session, request.RoleId, target, cancel, requirePermissions: true);
            // Never attach Staff authority to, or replace the credential of, someone who already has an account.
            if (await accounts.FindByEmailAsync(email, cancel) is not null) throw new IamException("EMAIL_ALREADY_REGISTERED", ErrorKind.Conflict);
            var creator = await accounts.FindAccountAsync(staff.Actor, cancel) ?? throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);
            var now = clock.GetUtcNow();
            var account = new Account { AccountId = Guid.NewGuid(), Email = email, DisplayName = profile.DisplayName, Phone = profile.Phone,
                Status = AccountStatus.ACTIVE, EmailVerifiedAt = now, CreationSource = AccountCreationSource.INVITATION,
                CreatedByAccountId = staff.Actor, StatusChangedAt = now, CreatedAt = now, UpdatedAt = now };
            accounts.AddRegistration(account, new() { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid(), UpdatedAt = now },
                new() { AccountId = account.AccountId, PasswordHash = hash, Algorithm = passwords.Algorithm, PasswordChangedAt = now,
                    CredentialVersion = 1, MustChangePassword = true });
            var assignment = RoleActions.NewAssignment(account.AccountId, role.RoleId, target, now, null,
                RoleGrantSourceType.MANUAL, null, now);
            transactions.Add(assignment);
            staff.Event("StaffAccountCreated", "Account", account.AccountId, account.AccountId, role.RoleId, target, assignment.AssignmentId, now);
            staff.Event("RoleAssignmentGranted", "AccountRoleAssignment", assignment.AssignmentId, account.AccountId, role.RoleId, target,
                assignment.AssignmentId, now);
            return new StaffActions.Issued(account, assignment.AssignmentId, role.Name, creator.DisplayName);
        }, ct);
        return new(created.Account.AccountId, created.AssignmentId, await staff.DeliverAsync(created, password, ct));
    }
}
