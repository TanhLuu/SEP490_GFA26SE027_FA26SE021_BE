using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListCompanyMemberships;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Queries;

// FN-030-03 View membership status, leave or rejoin (Business)
public sealed class ListCompanyMembershipsTests
{
    private readonly MembershipsWorld _w = new();

    [Fact, UnitCase("FN-030-03", "UTCID04", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN030_03_UTCID04_ReturnsAuthorizedMembershipPage()
    {
        var row = _w.ActiveMember();

        var result = await new ListCompanyMembershipsQueryHandler(_w.Display(), _w.Actor, _w.Store).Handle(new(TestData.CompanyId, 1, 10), default);

        Assert.Equal(row.MembershipId, Assert.Single(result.Items).MembershipId);
        Assert.Equal(1, result.Total);
        Assert.Equal(0, _w.Store.Saves);
    }
}
