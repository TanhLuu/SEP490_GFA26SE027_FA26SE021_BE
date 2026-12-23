using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackagePurchase;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPackages.Commands.PackagePurchase;

/// <summary>
/// Purchasing a package is idempotent per client request and creates an immutable pending purchase with one invoice without granting paid access before payment. Promotion eligibility follows rejoin rules.
/// </summary>
[Trait("Scope", "Core")]
public sealed class PackagePurchaseCommandHandlerTests
{
    private readonly MembershipPurchaseWorld _w = new() { Actor = { SuperAdmin = false } };
    private Membership PendingMember()
    {
        TestData.ApprovedBusiness(_w.Store); TestData.Package(_w.Store);
        return _w.Store.Seed(new Membership
        {
            MembershipId = Guid.NewGuid(),
            TenantId = TestData.TenantId,
            CompanyId = TestData.CompanyId,
            SourceType = MembershipSourceType.ADMIN_IMPORT,
            Status = MembershipStatus.PENDING_FEE,
            CreatedAt = TestData.Now.AddDays(-1),
            UpdatedAt = TestData.Now.AddDays(-1),
            Version = 1
        });
    }
    private MembershipPackageVersion Offer => _w.Store.Rows<MembershipPackageVersion>().OrderByDescending(v => v.Version).First();
    private readonly Guid _request = Guid.NewGuid();

    private Task<PackagePurchaseResult> Purchase(Membership member, Guid? request = null) =>
        new PackagePurchaseCommandHandler(_w.Actions()).Handle(new(TestData.CompanyId, member.MembershipId, new() { PackageVersionId = Offer.PackageVersionId, ClientRequestId = request ?? _request }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task CreatesImmutablePurchaseAndInvoiceOnlyOnce()
    {
        var member = PendingMember();

        var result = await Purchase(member);

        Assert.Equal((PackageSubscriptionStatus.PENDING, "PROVISIONED"), (result.Purchase.Subscription.Status, result.InvoiceProvisioningStatus));
        Assert.Equal(_w.Clock.GetUtcNow().AddHours(1), result.Purchase.Subscription.DueAt);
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

    private MembershipPackagePromotion Promotion() =>
        _w.Store.Seed(new MembershipPackagePromotion
        {
            PromotionId = Guid.NewGuid(),
            TenantId = TestData.TenantId,
            PackageId = Offer.PackageId,
            Name = "Ưu đãi hội viên",
            DiscountType = PromotionDiscountType.PERCENT,
            DiscountValue = 10,
            AppliesToNewPurchase = true,
            AppliesToRenewal = true,
            StartsAt = TestData.Now.AddDays(-10),
            EndsAt = TestData.Now.AddDays(30),
            CreatedAt = TestData.Now.AddDays(-12),
            UpdatedAt = TestData.Now.AddDays(-12)
        });

    private void Departure(Membership member, DateTimeOffset at, string action = "LEFT") =>
        _w.Store.Seed(new MembershipHistory
        {
            HistoryId = Guid.NewGuid(),
            MembershipId = member.MembershipId,
            ToStatus = MembershipStatus.CANCELLED,
            EventType = action,
            OccurredAt = at
        });

    [Trait("Type", "N")]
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

    [Trait("Type", "A")]
    [Fact]
    public async Task RejoiningStillAllowsAnUnusedPromotion()
    {
        var member = PendingMember();
        Promotion();
        Departure(member, TestData.Now.AddHours(-12));

        await Purchase(member);

        Assert.Equal(10_000m, Assert.Single(_w.Billing.Creates).DiscountAmount);
    }

    [Trait("Type", "A")]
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

    [Trait("Type", "A")]
    [Fact]
    public async Task OwnerOfAnotherCompanyIsRejectedBeforeAnyWrite()
    {
        var member = PendingMember();
        _w.Actor.Company = Guid.NewGuid();

        await Expect.Failure(() => Purchase(member), "COMPANY_OWNER_REQUIRED", 403);

        Assert.Equal(0, _w.Store.Saves);
        Assert.Empty(_w.Billing.Creates);
    }
}
