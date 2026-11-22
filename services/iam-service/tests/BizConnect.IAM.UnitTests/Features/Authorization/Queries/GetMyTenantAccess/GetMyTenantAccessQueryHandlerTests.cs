using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetMyTenantAccess;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Queries.GetMyTenantAccess;

public sealed class GetMyTenantAccessQueryHandlerTests
{
    private readonly IamHarness _h = new();
    private readonly FakeCurrent _me;
    private readonly Guid _tenant = Guid.NewGuid();

    public GetMyTenantAccessQueryHandlerTests() => _me = new FakeCurrent(_h.Accounts.Seed("aa@hiephoi.vn").AccountId, Guid.NewGuid());

    private Task<EffectivePermissions?> Access() =>
        new GetMyTenantAccessQueryHandler(_h.Rbac, _me, _h.Authorization, _h.Clock).Handle(new GetMyTenantAccessQuery(), default);

    [Fact]
    public async Task AdministratorSeesOwnAssociation()
    {
        _h.Rbac.Assign(_me.AccountId, _h.Rbac.SeedSystem("ASSOCIATION_ADMIN"), ScopeType.TENANT, _tenant);
        _h.Authorization.Roles.Add(new EffectiveRole("ASSOCIATION_ADMIN", "SYSTEM"));

        var access = await Access();

        Assert.NotNull(access);
        Assert.Equal(_tenant, access.ScopeId);
    }

    [Fact]
    public async Task StaffSeesAssociationOfItsCustomRole()
    {
        _h.Rbac.Assign(_me.AccountId, _h.Rbac.SeedCustom(_tenant), ScopeType.TENANT, _tenant);
        _h.Authorization.Roles.Add(new EffectiveRole("CONTENT_EDITOR", "CUSTOM"));

        Assert.NotNull(await Access());
    }

    [Fact]
    public async Task CustomRoleOfAnotherAssociationGivesNoAccess()
    {
        _h.Rbac.Assign(_me.AccountId, _h.Rbac.SeedCustom(Guid.NewGuid()), ScopeType.TENANT, _tenant);
        _h.Authorization.Roles.Add(new EffectiveRole("CONTENT_EDITOR", "CUSTOM"));

        Assert.Null(await Access());
    }

    [Fact]
    public async Task InactiveRoleGivesNoAccess()
    {
        _h.Rbac.Assign(_me.AccountId, _h.Rbac.SeedCustom(_tenant, status: RoleStatus.INACTIVE), ScopeType.TENANT, _tenant);
        _h.Authorization.Roles.Add(new EffectiveRole("CONTENT_EDITOR", "CUSTOM"));

        Assert.Null(await Access());
    }

    [Fact]
    public async Task BusinessOwnerHasNoAssociationAccess()
    {
        _h.Rbac.Assign(_me.AccountId, _h.Rbac.SeedSystem("BUSINESS_OWNER"), ScopeType.COMPANY, Guid.NewGuid());

        Assert.Null(await Access());
    }
}
