using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Administration;

/// <summary>Disabled-by-default operator bootstrap for an existing verified account; creates no default password or public route.</summary>
public sealed class SuperAdminBootstrapService(BootstrapSuperAdminOptions options, IAccountLifecycleStore accounts, ISystemRoleAssignmentService assignments)
{
    public async Task RunAsync(CancellationToken ct = default)
    {
        if (!options.Enabled) return;
        if (!options.IsValid()) throw new InvalidOperationException("BootstrapSuperAdmin requires an explicitly configured valid email.");
        var account = await accounts.FindByEmailAsync(AccountValidation.Email(options.Email), ct);
        if (account?.Status != AccountStatus.ACTIVE || account.EmailVerifiedAt is null)
            throw new InvalidOperationException("BootstrapSuperAdmin target must be an existing ACTIVE verified account.");
        await assignments.GrantAsync(new(account.AccountId, "SUPER_ADMIN", ScopeType.PLATFORM, null, RoleGrantSourceType.BOOTSTRAP), ct);
    }
}
