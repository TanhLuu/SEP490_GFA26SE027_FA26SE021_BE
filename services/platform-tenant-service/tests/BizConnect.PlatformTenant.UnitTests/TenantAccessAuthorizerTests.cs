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

        authorizer.EnsureTenantAccess(tenantId);
    }

    [Fact]
    public void EnsureTenantAccess_AssociationAdminInWrongTenant_Throws()
    {
        var authorizer = new TenantAccessAuthorizer(new StubCurrentAccount(
            Guid.NewGuid(),
            ["ASSOCIATION_ADMIN"],
            isSuperAdmin: false));

        Assert.Throws<ForbiddenException>(() =>
            authorizer.EnsureTenantAccess(Guid.NewGuid()));
    }

    private sealed class StubCurrentAccount(
        Guid? tenantId,
        IReadOnlyCollection<string> roles,
        bool isSuperAdmin) : ICurrentAccount
    {
        public bool IsAuthenticated => true;
        public Guid? AccountId => Guid.NewGuid();
        public Guid? TenantId => tenantId;
        public IReadOnlyCollection<string> Roles => roles;
        public IReadOnlyCollection<string> Permissions => [];
        public bool IsSuperAdmin => isSuperAdmin;
        public bool HasPermission(string permission) => false;
    }
}
