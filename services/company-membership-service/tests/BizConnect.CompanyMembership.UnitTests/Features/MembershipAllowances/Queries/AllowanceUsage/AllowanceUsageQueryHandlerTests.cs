using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceUsage;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipAllowances.Queries.AllowanceUsage;

public sealed class AllowanceUsageQueryHandlerTests
{
    private readonly MembershipAllowanceWorld _world = new();

    private Task<MembershipAllowancesView> Handle(bool association = false) =>
        new AllowanceUsageQueryHandler(_world.Actions(), _world.Actor).Handle(new(TestData.TenantId, TestData.CompanyId, association), default);

    [Fact]
    public async Task ReturnsUsageForOwner()
    {
        TestData.ApprovedBusiness(_world.Store);
        TestData.Member(_world.Store);

        var result = await Handle(association: false);

        Assert.NotNull(result);
    }

    [Fact]
    public async Task ReturnsUsageForAssociation()
    {
        TestData.ApprovedBusiness(_world.Store);
        TestData.Member(_world.Store);

        var result = await Handle(association: true);

        Assert.NotNull(result);
    }
}
