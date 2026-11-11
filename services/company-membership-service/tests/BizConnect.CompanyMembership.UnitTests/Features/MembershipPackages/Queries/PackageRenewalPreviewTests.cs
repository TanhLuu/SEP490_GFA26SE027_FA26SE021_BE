using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageRenewalPreview;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPackages.Queries;

// FN-028-02 View purchase history and reconciliation
public sealed class PackageRenewalPreviewTests
{
    private readonly MembershipPurchaseWorld _w = new();
    private Membership ActiveMember() { TestData.ApprovedBusiness(_w.Store); return TestData.Member(_w.Store); }
    private MembershipPackageVersion Offer => _w.Store.Rows<MembershipPackageVersion>().OrderByDescending(v=>v.Version).First();
    private MembershipPackageVersion Successor()
    {
        var package=_w.Store.Rows<MembershipPackage>().Single(); var prior=Offer;
        var next=_w.Store.Seed(new MembershipPackageVersion { PackageVersionId=Guid.NewGuid(),PackageId=package.PackageId,Version=2,Name=package.Name,Price=120_000,BillingCycle="YEARLY",AiQuestionsPerMonth=20,ConnectionRequestsPerMonth=5,MeetingRequestsPerMonth=5,MaxOpenBusinessNeeds=2,CreatedAt=TestData.Now });
        package.Price=next.Price; package.CurrentVersionId=next.PackageVersionId; package.CurrentVersion=2; return next;
    }

    [Fact, UnitCase("FN-028-02", "UTCID03", "N", Pre = "Active member; newer package version 120,000", Input = "Preview renewal",
        Return = "Starts at current end; price and benefits changed (100,000 → 120,000); nothing saved", Exception = "None")]
    public async Task FN028_02_UTCID03_ComparesPurchasedAndLatestOfferWithoutWriting()
    {
        var member = ActiveMember();
        var current = _w.Store.Rows<MembershipPackageSubscription>().Single();
        Successor();

        var result = await new PackageRenewalPreviewQueryHandler(_w.Actions(), _w.Store, _w.Clock, _w.Tenants, _w.Members()).Handle(new(TestData.CompanyId, member.MembershipId), default);

        Assert.Equal(current.SubscriptionId, result.SubscriptionId);
        Assert.Equal(current.EndsAt, result.StartsAt);
        Assert.True(result.PriceChanged);
        Assert.True(result.BenefitsChanged);
        Assert.Equal((100_000m, 120_000m), (result.CurrentConfiguration.Price, result.RenewalConfiguration.Price));
        Assert.Equal(0, _w.Store.Saves);
    }
}
