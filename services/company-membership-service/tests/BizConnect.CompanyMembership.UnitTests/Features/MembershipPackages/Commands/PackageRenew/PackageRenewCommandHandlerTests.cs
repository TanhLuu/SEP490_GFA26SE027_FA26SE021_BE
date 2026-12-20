using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRenew;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPackages.Commands.PackageRenew;

/// <summary>
/// Renewing uses the latest package offer and requires a matching renewal preview. The current paid invoice is never changed.
/// </summary>
[Trait("Scope", "Core")]
public sealed class PackageRenewCommandHandlerTests
{
    private readonly MembershipPurchaseWorld _w = new() { Actor = { SuperAdmin = false } };
    private Membership ActiveMember() { TestData.ApprovedBusiness(_w.Store); return TestData.Member(_w.Store); }
    private MembershipPackageVersion Offer => _w.Store.Rows<MembershipPackageVersion>().OrderByDescending(v => v.Version).First();
    private MembershipPackageVersion Successor()
    {
        var package = _w.Store.Rows<MembershipPackage>().Single();
        var next = _w.Store.Seed(new MembershipPackageVersion
        {
            PackageVersionId = Guid.NewGuid(),
            PackageId = package.PackageId,
            Version = 2,
            Name = package.Name,
            Price = 120_000,
            BillingCycle = "YEARLY",
            AiQuestionsPerMonth = 20,
            ConnectionRequestsPerMonth = 5,
            MeetingRequestsPerMonth = 5,
            MaxOpenBusinessNeeds = 2,
            CreatedAt = TestData.Now
        });
        package.Price = next.Price; package.CurrentVersionId = next.PackageVersionId; package.CurrentVersion = 2; return next;
    }

    private Task<PackagePurchaseResult> Renew(Membership member, Guid reference) =>
        new PackageRenewCommandHandler(_w.Actions()).Handle(new(TestData.CompanyId, member.MembershipId, new(Offer.PackageVersionId, reference, Guid.NewGuid())), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task RenewalUsesLatestOfferWithoutChangingCurrentInvoice()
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

    [Trait("Type", "A")]
    [Fact]
    public async Task StaleRenewalPreviewCannotBuy()
    {
        var member = ActiveMember();

        await Expect.Failure(() => Renew(member, Guid.NewGuid()), "RENEWAL_PREVIEW_CHANGED");
        Assert.Single(_w.Store.Rows<MembershipPackageSubscription>());
        Assert.Empty(_w.Billing.Creates);
    }

    [Trait("Type", "N")]
    [Theory]
    [InlineData(null, true)]
    [InlineData(1, false)]
    public async Task PriorPurchaseInSameMembershipOnlyBlocksRenewalWhenLimitIsReached(int? limit, bool discounted)
    {
        var member = ActiveMember();
        var first = Assert.Single(_w.Store.Rows<MembershipPackageSubscription>());
        var promotion = _w.Store.Seed(new MembershipPackagePromotion
        {
            PromotionId = Guid.NewGuid(),
            TenantId = TestData.TenantId,
            PackageId = Offer.PackageId,
            Name = "Renewal offer",
            DiscountType = PromotionDiscountType.PERCENT,
            DiscountValue = 10,
            AppliesToNewPurchase = true,
            AppliesToRenewal = true,
            RedemptionLimit = limit,
            StartsAt = first.CreatedAt.AddDays(-1),
            EndsAt = TestData.Now.AddDays(30),
            CreatedAt = first.CreatedAt.AddDays(-2),
            UpdatedAt = first.CreatedAt.AddDays(-2)
        });
        // A paid term already consumed one redemption in this membership.
        first.PromotionId = promotion.PromotionId;
        first.DiscountAmount = 10_000m;

        await Renew(member, first.SubscriptionId);

        var invoice = Assert.Single(_w.Billing.Creates);
        Assert.Equal(discounted ? 10_000m : (decimal?)null, invoice.DiscountAmount);
    }
}
