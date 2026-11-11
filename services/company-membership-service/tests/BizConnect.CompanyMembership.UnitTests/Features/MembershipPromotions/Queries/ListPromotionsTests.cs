using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Queries.ListPromotions;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPromotions.Queries;

// FN-029-01 Create and update offers
public sealed class ListPromotionsTests
{
    private readonly MembershipPromotionsWorld _w = new();

    [Fact, UnitCase("FN-029-01", "UTCID03", "N", Pre = "Package with a running promotion", Input = "List promotions",
        Return = "Promotion listed as RUNNING", Exception = "None")]
    public async Task FN029_01_UTCID03_ReturnsTenantPromotionsWithCurrentState()
    {
        var package = TestData.Package(_w.Store);
        var row = _w.Seed(package);

        var result = await new ListPromotionsQueryHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.TenantId, package.PackageId), default);

        Assert.Equal("RUNNING", Assert.Single(result).State);
        Assert.Equal(0, _w.Store.Saves);
    }
}
