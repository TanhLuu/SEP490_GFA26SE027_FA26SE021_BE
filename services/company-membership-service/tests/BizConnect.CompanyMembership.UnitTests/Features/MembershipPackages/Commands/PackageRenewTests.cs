using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRenew;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPackages.Commands;

// FN-028-01 Purchase, renew, change package or apply a prepaid term
public sealed class PackageRenewTests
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

    private Task<PackagePurchaseResult> Renew(Membership member, Guid reference) =>
        new PackageRenewCommandHandler(_w.Actions()).Handle(new(TestData.CompanyId, member.MembershipId, new(Offer.PackageVersionId, reference, Guid.NewGuid())), default);

    [Fact, UnitCase("FN-028-01", "UTCID08", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN028_01_UTCID08_RenewalUsesLatestOfferWithoutChangingCurrentInvoice()
    {
        var member = ActiveMember();
        var current = _w.Store.Rows<MembershipPackageSubscription>().Single();
        var oldInvoice = member.BillingInvoiceId;
        Successor();

        var result = await Renew(member, current.SubscriptionId);

        Assert.Equal((MembershipPackageOperation.RENEW, 120_000m), (result.Purchase.Subscription.Operation, result.Purchase.PackageVersion.Price));
        Assert.Equal(oldInvoice, _w.Store.Rows<Membership>().Single().BillingInvoiceId);
        Assert.Equal(100_000, _w.Store.Rows<MembershipPackageVersion>().Single(v => v.Version == 1).Price);
        Assert.Single(_w.Billing.Creates);
    }

    [Fact, UnitCase("FN-028-01", "UTCID09", "A", Pre = "Valid stored state", Input = "Wrong expected current subscription",
        Return = "No renewal or invoice", Exception = "BusinessException:409")]
    public async Task FN028_01_UTCID09_StaleRenewalPreviewCannotBuy()
    {
        var member = ActiveMember();

        await Expect.Failure(() => Renew(member, Guid.NewGuid()), "RENEWAL_PREVIEW_CHANGED");
        Assert.Single(_w.Store.Rows<MembershipPackageSubscription>());
        Assert.Empty(_w.Billing.Creates);
    }
}
