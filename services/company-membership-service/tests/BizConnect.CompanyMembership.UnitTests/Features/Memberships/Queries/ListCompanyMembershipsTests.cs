using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListCompanyMemberships;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Queries;

// FN-030-03 View membership status, leave the association or request to rejoin
public sealed class ListCompanyMembershipsTests
{
    private readonly MembershipsWorld _w = new();

    [Fact, UnitCase("FN-030-03", "UTCID03", "N", Pre = "Company with one membership", Input = "Owner lists memberships, page 1 size 10",
        Return = "That membership listed; total 1", Exception = "None")]
    public async Task FN030_03_UTCID03_ReturnsAuthorizedMembershipPage()
    {
        var row = _w.ActiveMember();

        var result = await new ListCompanyMembershipsQueryHandler(_w.Display(), _w.Actor, _w.Store).Handle(new(TestData.CompanyId, 1, 10), default);

        Assert.Equal(row.MembershipId, Assert.Single(result.Items).MembershipId);
        Assert.Equal(1, result.Total);
        Assert.Equal(0, _w.Store.Saves);
    }
}
