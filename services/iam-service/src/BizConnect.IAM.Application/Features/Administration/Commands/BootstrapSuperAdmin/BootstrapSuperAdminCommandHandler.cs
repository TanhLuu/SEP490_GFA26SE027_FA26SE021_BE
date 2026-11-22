using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Administration.Commands.BootstrapSuperAdmin;

/// <summary>Creates the first operator-configured administrator under the shared database RBAC lock; never adopts existing accounts.</summary>
public sealed class BootstrapSuperAdminCommandHandler(BootstrapSuperAdminOptions options, IAccountLifecycleStore accounts,
    ISystemRoleAssignmentService assignments, IAuthorizationStore authorization, ILastSuperAdminGuard guard,
    IPasswordHasher passwords, PasswordPolicy policy, TimeProvider clock)
    : IRequestHandler<BootstrapSuperAdminCommand, BootstrapSuperAdminResult>
{
    public Task<BootstrapSuperAdminResult> Handle(BootstrapSuperAdminCommand command, CancellationToken ct) => authorization.TransactionAsync(async cancel =>
    {
        var now = clock.GetUtcNow();
        // Check globally before reading/validating creation inputs. MFA-less existing admins also count.
        if (await guard.HasUsableSuperAdminAsync(now, cancel)) return BootstrapSuperAdminResult.ExistingAdmin;
        if (!options.Enabled) return BootstrapSuperAdminResult.Disabled;
        // Bootstrap is initial installation, not a recovery path for disabled/revoked administrators.
        if (await guard.HasAnySuperAdminAssignmentAsync(cancel))
            throw new InvalidOperationException("SUPER_ADMIN bootstrap refused: an administrator assignment already exists. Use the controlled account recovery process.");
        options.Validate(policy);
        var email = AccountValidation.Email(options.Email);
        if (await accounts.FindByEmailAsync(email, cancel) is not null)
            throw new InvalidOperationException("SUPER_ADMIN bootstrap refused: the configured email already belongs to an account. Existing accounts are never adopted.");
        var profile = AccountValidation.Profile(options.DisplayName, null);
        var account = new Account
        {
            AccountId = Guid.NewGuid(), Email = email, DisplayName = profile.DisplayName,
            Status = AccountStatus.ACTIVE, EmailVerifiedAt = now, CreationSource = AccountCreationSource.BOOTSTRAP,
            CreatedAt = now, UpdatedAt = now, StatusChangedAt = now
        };
        accounts.AddRegistration(account,
            new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid(), UpdatedAt = now },
            new PasswordCredential
            {
                AccountId = account.AccountId, PasswordHash = passwords.HashPassword(options.InitialPassword), Algorithm = passwords.Algorithm,
                PasswordChangedAt = now, CredentialVersion = 1, MustChangePassword = true
            });
        // The trusted grant service must see/lock the new account. This flush does not commit;
        // failure during grant rolls back account, credential, security state and events together.
        await authorization.FlushAsync(cancel);
        await assignments.GrantAsync(new(account.AccountId, "SUPER_ADMIN", ScopeType.PLATFORM, null, RoleGrantSourceType.BOOTSTRAP), cancel);
        return BootstrapSuperAdminResult.Created;
    }, ct);
}
