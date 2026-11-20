using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackagePurchase;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPackages.Commands.PackagePurchase;

public sealed class PackagePurchaseCommandHandlerTests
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

    [Fact]
    public async Task CreatesImmutablePurchaseAndInvoiceOnlyOnce()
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

    [Fact]
    public async Task SecondPendingPurchaseIsRejected()
    {
        var member = PendingMember();

        await Purchase(member);

        await Expect.Failure(() => Purchase(member, Guid.NewGuid()), "PENDING_PACKAGE_PURCHASE_EXISTS");
        Assert.Single(_w.Store.Rows<MembershipPackageSubscription>());
        Assert.Single(_w.Billing.Creates);
    }

    [Fact]
    public async Task BillingFailureLeavesRetryablePurchase()
    {
        var member = PendingMember();
        _w.Billing.CreateFailure = new BusinessException(503, "BILLING_UNAVAILABLE");

        var result = await Purchase(member);

        Assert.Equal("BILLING_UNAVAILABLE", result.InvoiceProvisioningStatus);
        Assert.Null(_w.Store.Rows<MembershipPackageSubscription>().Single().BillingInvoiceId);
        Assert.Equal(PackageSubscriptionStatus.PENDING, _w.Store.Rows<MembershipPackageSubscription>().Single().Status);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact]
    public async Task CancelledMembershipCannotPurchase()
    {
        var member = PendingMember();
        member.Status = MembershipStatus.CANCELLED;

        await Expect.Failure(() => Purchase(member), "MEMBERSHIP_PURCHASE_NOT_ALLOWED");
        Assert.Empty(_w.Store.Rows<MembershipPackageSubscription>());
        Assert.Empty(_w.Billing.Creates);
    }
}
