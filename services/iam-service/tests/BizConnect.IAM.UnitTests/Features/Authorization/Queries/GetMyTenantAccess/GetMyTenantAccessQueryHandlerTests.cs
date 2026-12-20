using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetMyTenantAccess;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Queries.GetMyTenantAccess;

/// <summary>
/// Resolve association access for administrators and for staff with a tenant-specific custom role.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetMyTenantAccessQueryHandlerTests
{
    private readonly IamHarness _h = new();
    private readonly FakeCurrent _me;
    private readonly Guid _tenant = Guid.NewGuid();

    public GetMyTenantAccessQueryHandlerTests() => _me = new FakeCurrent(_h.Accounts.Seed("aa@hiephoi.vn").AccountId, Guid.NewGuid());

    private Task<EffectivePermissions?> Access() =>
        new GetMyTenantAccessQueryHandler(_h.Rbac, _me, _h.Authorization, _h.Clock).Handle(new GetMyTenantAccessQuery(), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task AdministratorSeesOwnAssociation()
    {
        _h.Rbac.Assign(_me.AccountId, _h.Rbac.SeedSystem("ASSOCIATION_ADMIN"), ScopeType.TENANT, _tenant);
        _h.Authorization.Roles.Add(new EffectiveRole("ASSOCIATION_ADMIN", "SYSTEM"));

        var access = await Access();

        Assert.NotNull(access);
        Assert.Equal(_tenant, access.ScopeId);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task StaffSeesAssociationOfItsCustomRole()
    {
        _h.Rbac.Assign(_me.AccountId, _h.Rbac.SeedCustom(_tenant), ScopeType.TENANT, _tenant);
        _h.Authorization.Roles.Add(new EffectiveRole("CONTENT_EDITOR", "CUSTOM"));

        Assert.NotNull(await Access());
    }
}
