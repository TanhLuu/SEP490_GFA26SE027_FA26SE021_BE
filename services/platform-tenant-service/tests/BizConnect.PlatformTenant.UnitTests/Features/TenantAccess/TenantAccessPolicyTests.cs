using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantAccess;

// FN-017-01 View features, quotas and usage
public sealed class TenantAccessPolicyTests
{
    private readonly TestAccount _actor = new() { IsSuperAdmin = false };

    [Fact, UnitCase("FN-017-01", "UTCID02", "N", Pre = "Account bound to requested tenant with live permission", Input = "Profile read permission",
        Return = "Access allowed", Exception = "None")]
    public void FN017_01_UTCID02_AllowsOnlyGrantedTenantPermission()
    {
        _actor.Granted.Add(TenantPermissions.ProfileRead);
        new TenantAccessPolicy(_actor).EnsureTenantAccess(TestData.TenantId, TenantPermissions.ProfileRead);

        Assert.True(_actor.HasPermission(TenantPermissions.ProfileRead));
    }

    [Fact, UnitCase("FN-017-01", "UTCID07", "A", Pre = "AA role without live IAM permission", Input = "Profile read permission",
        Return = "Access denied", Exception = "ForbiddenException")]
    public void FN017_01_UTCID07_RoleNameAloneDoesNotGrantAccess()
    {
        _actor.Roles = ["ASSOCIATION_ADMIN"];

        Assert.Throws<ForbiddenException>(() => new TenantAccessPolicy(_actor).EnsureTenantAccess(TestData.TenantId, TenantPermissions.ProfileRead));
    }
}
