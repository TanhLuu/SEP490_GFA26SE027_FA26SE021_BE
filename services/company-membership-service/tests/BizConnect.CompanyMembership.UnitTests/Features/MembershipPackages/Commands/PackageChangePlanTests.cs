using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageChangePlan;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPackages.Commands;

// FN-028-01 Purchase, renew, change package or apply a prepaid term
public sealed class PackageChangePlanTests
{
    private readonly MembershipPurchaseWorld _w = new();
    private Membership ActiveMember() { TestData.ApprovedBusiness(_w.Store); return TestData.Member(_w.Store); }
    private MembershipPackageVersion Offer => _w.Store.Rows<MembershipPackageVersion>().OrderByDescending(v=>v.Version).First();

    private Task<PackagePurchaseResult> Change(Membership member, Guid offer, bool accept = true) =>
        new PackageChangePlanCommandHandler(_w.Actions()).Handle(new(TestData.CompanyId, member.MembershipId, new(offer, Guid.NewGuid(), accept)), default);

    [Fact, UnitCase("FN-028-01", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN028_01_UTCID01_CreatesChangePurchaseWithoutActivatingBeforePayment()
    {
        var member = ActiveMember();
        var original = member.PackageId;
        var target = TestData.Package(_w.Store, 200_000);
        target.Code = "PREMIUM";

        var result = await Change(member, target.CurrentVersionId!.Value);

        Assert.Equal(MembershipPackageOperation.CHANGE_PLAN, result.Purchase.Subscription.Operation);
        Assert.Equal(PackageSubscriptionStatus.PENDING, result.Purchase.Subscription.Status);
        Assert.Equal(original, _w.Store.Rows<Membership>().Single().PackageId);
        Assert.Single(_w.Billing.Creates);
    }

    [Fact, UnitCase("FN-028-01", "UTCID02", "A", Pre = "Valid stored state", Input = "Change without accepting remaining-time loss",
        Return = "No purchase", Exception = "BusinessException:400")]
    public async Task FN028_01_UTCID02_RemainingTimeLossRequiresExplicitConsent()
    {
        var member = ActiveMember();

        await Expect.Failure(() => Change(member, Offer.PackageVersionId, false), "REMAINING_TIME_LOSS_ACCEPTANCE_REQUIRED");
        Assert.Single(_w.Store.Rows<MembershipPackageSubscription>());
        Assert.Empty(_w.Billing.Creates);
    }
}
