using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListCompanyMemberships;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Queries.ListCompanyMemberships;

public sealed class ListCompanyMembershipsQueryHandlerTests
{
    private readonly MembershipsWorld _w = new();

    [Fact]
    public async Task ReturnsAuthorizedMembershipPage()
    {
        var row = _w.ActiveMember();

        var result = await new ListCompanyMembershipsQueryHandler(_w.Display(), _w.Actor, _w.Store).Handle(new(TestData.CompanyId, 1, 10), default);

        Assert.Equal(row.MembershipId, Assert.Single(result.Items).MembershipId);
        Assert.Equal(1, result.Total);
        Assert.Equal(0, _w.Store.Saves);
    }
}
