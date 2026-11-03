using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantAccess;

// FN-017-02 Configure association features
public sealed class TenantAccessPolicyTests
{
    private readonly TestAccount _actor = new() { IsSuperAdmin = false };

    [Fact, UnitCase("FN-017-02", "UTCID01", "N", Pre = "Account bound to requested tenant with live permission", Input = "Profile read permission",
        Return = "Access allowed", Exception = "None")]
    public void FN017_02_UTCID01_AllowsOnlyGrantedTenantPermission()
    {
        _actor.Granted.Add(TenantPermissions.ProfileRead);
        new TenantAccessPolicy(_actor).EnsureTenantAccess(TestData.TenantId, TenantPermissions.ProfileRead);

        Assert.True(_actor.HasPermission(TenantPermissions.ProfileRead));
    }

    [Fact, UnitCase("FN-017-02", "UTCID02", "A", Pre = "AA role without live IAM permission", Input = "Profile read permission",
        Return = "Access denied", Exception = "ForbiddenException")]
    public void FN017_02_UTCID02_RoleNameAloneDoesNotGrantAccess()
    {
        _actor.Roles = ["ASSOCIATION_ADMIN"];

        Assert.Throws<ForbiddenException>(() => new TenantAccessPolicy(_actor).EnsureTenantAccess(TestData.TenantId, TenantPermissions.ProfileRead));
    }
}
