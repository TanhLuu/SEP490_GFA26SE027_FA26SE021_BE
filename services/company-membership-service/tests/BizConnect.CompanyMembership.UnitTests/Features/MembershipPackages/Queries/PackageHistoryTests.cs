using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageHistory;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPackages.Queries;

// FN-028-02 View purchase history and reconciliation
public sealed class PackageHistoryTests
{
    private readonly MembershipPurchaseWorld _w = new();
    private Membership ActiveMember() { TestData.ApprovedBusiness(_w.Store); return TestData.Member(_w.Store); }

    [Fact, UnitCase("FN-028-02", "UTCID02", "N", Pre = "Active member with one paid term", Input = "View package history",
        Return = "PAID term at 100,000 with its end date", Exception = "None")]
    public async Task FN028_02_UTCID02_ReturnsPurchasedSnapshotAndPeriod()
    {
        var member = ActiveMember();

        var result = await new PackageHistoryQueryHandler(_w.Actions(), _w.Store).Handle(new(TestData.CompanyId, member.MembershipId), default);
        var row = Assert.Single(result);

        Assert.Equal((PackageSubscriptionStatus.PAID, 100_000m), (row.Subscription.Status, row.PackageVersion.Price));
        Assert.Equal(member.EndsAt, row.Subscription.EndsAt);
        Assert.Equal(0, _w.Store.Saves);
    }
}
