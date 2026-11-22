using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Queries.GetCompanyMembership;

public sealed class GetCompanyMembershipQueryHandlerTests
{
    private readonly MembershipsWorld _w = new();

    [Fact]
    public async Task ReturnsNamedMembershipAndCurrentPaidPeriod()
    {
        var row = _w.ActiveMember();

        var result = await new GetCompanyMembershipQueryHandler(_w.Display(), _w.Store, _w.Actor).Handle(new(TestData.CompanyId, row.MembershipId), default);

        Assert.Equal((row.MembershipId, "Hoa Binh Trading", "Standard"), (result.MembershipId, result.CompanyName, result.PackageName));
        Assert.Equal(row.EndsAt, result.CurrentTermEndsAt);
        Assert.Equal(0, _w.Store.Saves);
    }
}
