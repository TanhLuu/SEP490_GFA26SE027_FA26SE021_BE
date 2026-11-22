using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetMyCompanyAccess;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Queries.GetMyCompanyAccess;

public sealed class GetMyCompanyAccessQueryHandlerTests
{
    private readonly IamHarness _h = new();
    private readonly FakeCurrent _me;
    private readonly Guid _company = Guid.NewGuid();

    public GetMyCompanyAccessQueryHandlerTests()
    {
        _me = new FakeCurrent(_h.Accounts.Seed("ceo@abc.vn").AccountId, Guid.NewGuid());
        _h.Authorization.Roles.Add(new EffectiveRole("BUSINESS_OWNER", "SYSTEM"));
    }

    private Task<EffectivePermissions?> Access() =>
        new GetMyCompanyAccessQueryHandler(_h.Rbac, _me, _h.Authorization, _h.Clock).Handle(new GetMyCompanyAccessQuery(), default);

    [Fact]
    public async Task OwnerSeesCompanyPermissions()
    {
        _h.Rbac.Assign(_me.AccountId, _h.Rbac.SeedSystem("BUSINESS_OWNER"), ScopeType.COMPANY, _company);

        var access = await Access();

        Assert.NotNull(access);
        Assert.Equal((ScopeType.COMPANY, _company), (access.ScopeType, access.ScopeId!.Value));
    }

    [Fact]
    public async Task AccountWithoutRoleHasNoCompanyAccess() => Assert.Null(await Access());

    [Fact]
    public async Task AssociationRoleIsNotCompanyAccess()
    {
        _h.Rbac.Assign(_me.AccountId, _h.Rbac.SeedSystem("ASSOCIATION_ADMIN"), ScopeType.TENANT, Guid.NewGuid());

        Assert.Null(await Access());
    }

    [Fact]
    public async Task ExpiredOwnershipHasNoAccess()
    {
        var assignment = _h.Rbac.Assign(_me.AccountId, _h.Rbac.SeedSystem("BUSINESS_OWNER"), ScopeType.COMPANY, _company);
        assignment.ExpiresAt = FixedClock.T0;

        Assert.Null(await Access());
    }
}
