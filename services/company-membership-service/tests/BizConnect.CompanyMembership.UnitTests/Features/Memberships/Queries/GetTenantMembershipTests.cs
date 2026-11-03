using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetTenantMembership;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Queries;

// FN-030-01 View member list, profile and history (AA)
public sealed class GetTenantMembershipTests
{
    private readonly MembershipsWorld _w = new();

    [Fact, UnitCase("FN-030-01", "UTCID06", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN030_01_UTCID06_ReturnsNamedMembershipAndCurrentPaidPeriod()
    {
        var row = _w.ActiveMember();

        var result = await new GetTenantMembershipQueryHandler(_w.Display(), _w.Store, _w.Actor).Handle(new(TestData.TenantId, row.MembershipId), default);

        Assert.Equal((row.MembershipId, "Hoa Binh Trading", "Standard"), (result.MembershipId, result.CompanyName, result.PackageName));
        Assert.Equal(row.EndsAt, result.CurrentTermEndsAt);
        Assert.Equal(0, _w.Store.Saves);
    }
}
