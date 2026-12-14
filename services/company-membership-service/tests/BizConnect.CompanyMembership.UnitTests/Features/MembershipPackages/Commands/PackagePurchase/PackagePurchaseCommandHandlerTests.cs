using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackagePurchase;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRenew;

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

    private MembershipPackagePromotion Promotion(int? limit = null) =>
        _w.Store.Seed(new MembershipPackagePromotion
        {
            PromotionId = Guid.NewGuid(), TenantId = TestData.TenantId, PackageId = Offer.PackageId,
            Name = "Ưu đãi hội viên", DiscountType = PromotionDiscountType.PERCENT, DiscountValue = 10,
            AppliesToNewPurchase = true, AppliesToRenewal = true, RedemptionLimit = limit,
            StartsAt = TestData.Now.AddDays(-10), EndsAt = TestData.Now.AddDays(30),
            CreatedAt = TestData.Now.AddDays(-12), UpdatedAt = TestData.Now.AddDays(-12)
        });

    private void Departure(Membership member, DateTimeOffset at, string action = "LEFT") =>
        _w.Store.Seed(new MembershipHistory
        {
            HistoryId = Guid.NewGuid(), MembershipId = member.MembershipId,
            ToStatus = MembershipStatus.CANCELLED, EventType = action, OccurredAt = at
        });

    [Theory]
    [InlineData("LEFT")]
    [InlineData("TERMINATED")]
    public async Task RejoiningExcludesPromotionsUsedBeforeTheLatestDeparture(string action)
    {
        var member = PendingMember();
        Promotion();
        Departure(member, TestData.Now.AddHours(-12));
        await Purchase(member);
        var first = Assert.Single(_w.Store.Rows<MembershipPackageSubscription>());
        first.Status = PackageSubscriptionStatus.PAID;
        first.StartsAt = TestData.Now;
        first.EndsAt = TestData.Now.AddYears(1);
        first.ReplacedAt = TestData.Now.AddDays(1);
        Departure(member, first.ReplacedAt.Value, action);
        _w.Clock.Now = TestData.Now.AddDays(2);
        member.PackageId = null;
        member.BillingInvoiceId = null;

        await Purchase(member, Guid.NewGuid());

        Assert.Equal(10_000m, _w.Billing.Creates[0].DiscountAmount);
        Assert.Null(_w.Billing.Creates[1].DiscountAmount);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(1, false)]
    public async Task PurchaseAndRenewalShareThePromotionUntilItsLimitIsReached(int? limit, bool discounted)
    {
        var member = PendingMember();
        Promotion(limit);
        await Purchase(member);
        var first = Assert.Single(_w.Store.Rows<MembershipPackageSubscription>());
        first.Status = PackageSubscriptionStatus.PAID;
        member.Status = MembershipStatus.ACTIVE;
        member.StartsAt = first.StartsAt = TestData.Now;
        member.EndsAt = first.EndsAt = TestData.Now.AddYears(1);
        _w.Clock.Now = TestData.Now.AddDays(1);

        await new PackageRenewCommandHandler(_w.Actions()).Handle(new(TestData.CompanyId, member.MembershipId,
            new(Offer.PackageVersionId, first.SubscriptionId, Guid.NewGuid())), default);

        Assert.Equal(10_000m, _w.Billing.Creates[0].DiscountAmount);
        Assert.Equal(discounted ? 10_000m : (decimal?)null, _w.Billing.Creates[1].DiscountAmount);
    }

    [Fact]
    public async Task RejoiningStillAllowsAnUnusedPromotion()
    {
        var member = PendingMember();
        Promotion();
        Departure(member, TestData.Now.AddHours(-12));

        await Purchase(member);

        Assert.Equal(10_000m, Assert.Single(_w.Billing.Creates).DiscountAmount);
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

}
