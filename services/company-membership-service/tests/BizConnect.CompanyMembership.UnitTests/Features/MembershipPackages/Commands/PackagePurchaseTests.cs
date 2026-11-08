using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackagePurchase;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPackages.Commands;

// FN-028-01 Purchase, renew, change package or apply a prepaid term
public sealed class PackagePurchaseTests
{
    private readonly MembershipPurchaseWorld _w = new();
    private Membership PendingMember()
    {
        TestData.ApprovedBusiness(_w.Store); TestData.Package(_w.Store);
        return _w.Store.Seed(new Membership { MembershipId=Guid.NewGuid(),TenantId=TestData.TenantId,CompanyId=TestData.CompanyId,SourceType=MembershipSourceType.ADMIN_IMPORT,Status=MembershipStatus.PENDING_FEE,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),Version=1 });
    }
    private MembershipPackageVersion Offer => _w.Store.Rows<MembershipPackageVersion>().OrderByDescending(v=>v.Version).First();
    private readonly Guid _request=Guid.NewGuid();

    private Task<PackagePurchaseResult> Purchase(Membership member, Guid? request = null) =>
        new PackagePurchaseCommandHandler(_w.Actions()).Handle(new(TestData.CompanyId, member.MembershipId, new() { PackageVersionId = Offer.PackageVersionId, ClientRequestId = request ?? _request }), default);

    [Fact, UnitCase("FN-028-01", "UTCID05", "N", Pre = "Valid stored state", Input = "Valid request; then replay the same request",
        Return = "Expected result and side effects; replay does not repeat the state change or side effects", Exception = "None")]
    public async Task FN028_01_UTCID05_CreatesImmutablePurchaseAndInvoiceOnlyOnce()
    {
        var member = PendingMember();

        var result = await Purchase(member);

        Assert.Equal((PackageSubscriptionStatus.PENDING, "PROVISIONED"), (result.Purchase.Subscription.Status, result.InvoiceProvisioningStatus));
        Assert.Equal(_w.Clock.GetUtcNow().AddHours(2), result.Purchase.Subscription.DueAt);
        Assert.Equal(100_000, Assert.Single(_w.Billing.Creates).Amount);
        Assert.Equal(Offer.PackageVersionId, _w.Billing.Creates[0].PackageVersionId);
        Assert.Equal(MembershipStatus.PENDING_FEE, _w.Store.Rows<Membership>().Single().Status);
        Assert.Null(_w.Store.Rows<Membership>().Single().ActivatedAt);

        var replay = await Purchase(member);

        Assert.Equal(result.Purchase.Subscription.SubscriptionId, replay.Purchase.Subscription.SubscriptionId);
        Assert.Single(_w.Store.Rows<MembershipPackageSubscription>());
        Assert.Single(_w.Billing.Creates);
        Assert.Equal(2, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-028-01", "UTCID06", "A", Pre = "Unpaid purchase already pending", Input = "Different client ID",
        Return = "No second invoice", Exception = "BusinessException:409")]
    public async Task FN028_01_UTCID06_SecondPendingPurchaseIsRejected()
    {
        var member = PendingMember();

        await Purchase(member);

        await Expect.Failure(() => Purchase(member, Guid.NewGuid()), "PENDING_PACKAGE_PURCHASE_EXISTS");
        Assert.Single(_w.Store.Rows<MembershipPackageSubscription>());
        Assert.Single(_w.Billing.Creates);
    }

    [Fact, UnitCase("FN-028-01", "UTCID07", "A", Pre = "Billing invoice creation unavailable", Input = "Valid request",
        Return = "Unpaid intent retained for retry", Exception = "None")]
    public async Task FN028_01_UTCID07_BillingFailureLeavesRetryablePurchase()
    {
        var member = PendingMember();
        _w.Billing.CreateFailure = new BusinessException(503, "BILLING_UNAVAILABLE");

        var result = await Purchase(member);

        Assert.Equal("BILLING_UNAVAILABLE", result.InvoiceProvisioningStatus);
        Assert.Null(_w.Store.Rows<MembershipPackageSubscription>().Single().BillingInvoiceId);
        Assert.Equal(PackageSubscriptionStatus.PENDING, _w.Store.Rows<MembershipPackageSubscription>().Single().Status);
        Assert.Equal(1, _w.Store.Saves);
    }
}
