using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Queries;

// FN-030-03 View membership status, leave or rejoin (Business)
public sealed class GetCompanyMembershipTests
{
    private readonly MembershipsWorld _w = new();

    [Fact, UnitCase("FN-030-03", "UTCID04", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN030_03_UTCID04_ReturnsNamedMembershipAndCurrentPaidPeriod()
    {
        var row = _w.ActiveMember();

        var result = await new GetCompanyMembershipQueryHandler(_w.Display(), _w.Store, _w.Actor).Handle(new(TestData.CompanyId, row.MembershipId), default);

        Assert.Equal((row.MembershipId, "Hoa Binh Trading", "Standard"), (result.MembershipId, result.CompanyName, result.PackageName));
        Assert.Equal(row.EndsAt, result.CurrentTermEndsAt);
        Assert.Equal(0, _w.Store.Saves);
    }
}
