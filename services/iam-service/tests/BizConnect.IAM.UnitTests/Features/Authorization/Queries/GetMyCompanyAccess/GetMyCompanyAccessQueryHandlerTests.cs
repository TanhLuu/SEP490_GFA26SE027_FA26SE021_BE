using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetMyCompanyAccess;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Queries.GetMyCompanyAccess;

/// <summary>
/// Company access comes from the current owner assignment. An account without that role has no company
/// permissions.
/// </summary>
[Trait("Scope", "Core")]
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

    [Trait("Type", "N")]
    [Fact]
    public async Task OwnerSeesCompanyPermissions()
    {
        _h.Rbac.Assign(_me.AccountId, _h.Rbac.SeedSystem("BUSINESS_OWNER"), ScopeType.COMPANY, _company);

        var access = await Access();

        Assert.NotNull(access);
        Assert.Equal((ScopeType.COMPANY, _company), (access.ScopeType, access.ScopeId!.Value));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AccountWithoutRoleHasNoCompanyAccess() => Assert.Null(await Access());
}
