using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Queries;

// FN-030-03 View membership status, leave the association or request to rejoin
public sealed class GetCompanyMembershipTests
{
    private readonly MembershipsWorld _w = new();

    [Fact, UnitCase("FN-030-03", "UTCID02", "N", Pre = "Active member on Standard", Input = "Owner opens the membership",
        Return = "Company name, package name and current term end returned", Exception = "None")]
    public async Task FN030_03_UTCID02_ReturnsNamedMembershipAndCurrentPaidPeriod()
    {
        var row = _w.ActiveMember();

        var result = await new GetCompanyMembershipQueryHandler(_w.Display(), _w.Store, _w.Actor).Handle(new(TestData.CompanyId, row.MembershipId), default);

        Assert.Equal((row.MembershipId, "Hoa Binh Trading", "Standard"), (result.MembershipId, result.CompanyName, result.PackageName));
        Assert.Equal(row.EndsAt, result.CurrentTermEndsAt);
        Assert.Equal(0, _w.Store.Saves);
    }
}
