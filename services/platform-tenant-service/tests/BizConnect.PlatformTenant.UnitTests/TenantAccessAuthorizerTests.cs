using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class TenantAccessAuthorizerTests
{
    [Fact]
    public void EnsureTenantAccess_AssociationAdminInCorrectTenant_Succeeds()
    {
        var tenantId = Guid.NewGuid();
        var authorizer = new TenantAccessAuthorizer(new StubCurrentAccount(
            tenantId,
            ["ASSOCIATION_ADMIN"],
            isSuperAdmin: false));

        authorizer.EnsureTenantAccess(tenantId, TenantPermissions.ProfileRead);
    }

    [Fact]
    public void EnsureTenantAccess_AssociationAdminInWrongTenant_Throws()
    {
        var authorizer = new TenantAccessAuthorizer(new StubCurrentAccount(
            Guid.NewGuid(),
            ["ASSOCIATION_ADMIN"],
            isSuperAdmin: false));

        Assert.Throws<ForbiddenException>(() =>
            authorizer.EnsureTenantAccess(Guid.NewGuid(), TenantPermissions.ProfileRead));
    }

    [Fact]
    public void SuperAdmin_CanAccessKnownPermissionWithoutTenantClaim()
    {
        var authorizer = new TenantAccessAuthorizer(new StubCurrentAccount(null, ["SUPER_ADMIN"], true));
        authorizer.EnsureTenantAccess(Guid.NewGuid(), TenantPermissions.FeatureConfigure);
    }

    [Fact]
    public void CustomStaff_WithPermissionAndCorrectScope_IsAllowed()
    {
        var tenantId = Guid.NewGuid();
        var authorizer = new TenantAccessAuthorizer(new StubCurrentAccount(tenantId, ["CUSTOM_STAFF"], false,
            [TenantPermissions.FeatureConfigure]));
        authorizer.EnsureTenantAccess(tenantId, TenantPermissions.FeatureConfigure);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void CustomStaff_RequiresBothPermissionAndScope(bool hasPermission, bool correctScope)
    {
        var tenantId = Guid.NewGuid();
        var authorizer = new TenantAccessAuthorizer(new StubCurrentAccount(correctScope ? tenantId : Guid.NewGuid(),
            ["CUSTOM_STAFF"], false, hasPermission ? [TenantPermissions.FeatureConfigure] : []));
        Assert.Throws<ForbiddenException>(() => authorizer.EnsureTenantAccess(tenantId, TenantPermissions.FeatureConfigure));
    }

    [Theory]
    [InlineData("SUPER_ADMIN", true)]
    [InlineData("ASSOCIATION_ADMIN", false)]
    [InlineData("CUSTOM_STAFF", false)]
    public void UnknownPermission_IsDeniedEvenIfPresentInToken(string role, bool superAdmin)
    {
        var tenantId = Guid.NewGuid();
        var authorizer = new TenantAccessAuthorizer(new StubCurrentAccount(tenantId, [role], superAdmin, ["UNKNOWN"]));
        Assert.Throws<ForbiddenException>(() => authorizer.EnsureTenantAccess(tenantId, "UNKNOWN"));
    }

    [Fact]
    public void UnauthenticatedContext_DoesNotGetRoleBypass()
    {
        var authorizer = new TenantAccessAuthorizer(new StubCurrentAccount(null, ["SUPER_ADMIN"], true, authenticated: false));
        Assert.Throws<ForbiddenException>(() => authorizer.EnsureTenantAccess(Guid.NewGuid(), TenantPermissions.ProfileRead));
    }

    private sealed class StubCurrentAccount(
        Guid? tenantId,
        IReadOnlyCollection<string> roles,
        bool isSuperAdmin,
        IReadOnlyCollection<string>? permissions = null,
        bool authenticated = true) : ICurrentAccount
    {
        public bool IsAuthenticated => authenticated;
        public Guid? AccountId => Guid.NewGuid();
        public Guid? TenantId => tenantId;
        public IReadOnlyCollection<string> Roles => roles;
        public IReadOnlyCollection<string> Permissions => permissions ?? [];
        public bool IsSuperAdmin => isSuperAdmin;
        public bool HasPermission(string permission) => Permissions.Contains(permission);
    }
}
