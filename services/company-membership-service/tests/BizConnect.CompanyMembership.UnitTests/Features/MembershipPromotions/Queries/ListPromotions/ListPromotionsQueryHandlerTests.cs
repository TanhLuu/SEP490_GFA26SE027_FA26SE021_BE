using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Queries.ListPromotions;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPromotions.Queries.ListPromotions;

public sealed class ListPromotionsQueryHandlerTests
{
    private readonly MembershipPromotionsWorld _w = new();

    [Fact]
    public async Task ReturnsTenantPromotionsWithCurrentState()
    {
        var package = TestData.Package(_w.Store);
        var row = _w.Seed(package);

        var result = await new ListPromotionsQueryHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.TenantId, package.PackageId), default);

        Assert.Equal("RUNNING", Assert.Single(result).State);
        Assert.Equal(0, _w.Store.Saves);
    }
}
