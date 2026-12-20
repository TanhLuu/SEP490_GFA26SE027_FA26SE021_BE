using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetMembershipOptions;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipCatalog.Queries.GetMembershipOptions;

/// <summary>
/// Purchase options require an active verified company and an operational association. Unavailable promotions are hidden and the platform question ceiling is applied.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetMembershipOptionsQueryHandlerTests
{
    private readonly MembershipCatalogWorld _w = new();

    [Trait("Type", "N")]
    [Fact]
    public async Task ReturnsPaidOptionsForVerifiedBusiness()
    {
        TestData.ApprovedBusiness(_w.Store);
        var package = TestData.Package(_w.Store);

        var result = await new GetMembershipOptionsQueryHandler(_w.Actions(), _w.Store, _w.Actor, _w.Tenants).Handle(new(TestData.CompanyId, TestData.TenantId), default);

        Assert.Equal(package.PackageId, Assert.Single(result.Packages).PackageId);
        Assert.Equal("PACKAGE_VERSION_PRICE", result.AuthoritativeFeeStatus);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Trait("Type", "N")]
    [Theory]
    [InlineData(-4, Domain.Enums.PackageSubscriptionStatus.PAID, false)]
    [InlineData(-1, Domain.Enums.PackageSubscriptionStatus.PAID, true)]
    [InlineData(-4, Domain.Enums.PackageSubscriptionStatus.VOID, true)]
    [InlineData(-2, Domain.Enums.PackageSubscriptionStatus.PAID, true)]
    public async Task OnlyNonVoidUseBeforeDepartureHidesTheOffer(
        int purchaseDay, Domain.Enums.PackageSubscriptionStatus status, bool visible)
    {
        TestData.ApprovedBusiness(_w.Store);
        var package = TestData.Package(_w.Store);
        var promotion = _w.Store.Seed(new MembershipPackagePromotion
        {
            PromotionId = Guid.NewGuid(),
            TenantId = TestData.TenantId,
            PackageId = package.PackageId,
            Name = "Ưu đãi",
            DiscountType = Domain.Enums.PromotionDiscountType.PERCENT,
            DiscountValue = 10,
            AppliesToNewPurchase = true,
            AppliesToRenewal = true,
            StartsAt = TestData.Now.AddDays(-7),
            EndsAt = TestData.Now.AddDays(30),
            CreatedAt = TestData.Now.AddDays(-8),
            UpdatedAt = TestData.Now.AddDays(-8)
        });
        Task<Application.Features.MembershipCatalog.MembershipOptions> Options() => new GetMembershipOptionsQueryHandler(_w.Actions(), _w.Store, _w.Actor, _w.Tenants).Handle(new(TestData.CompanyId, TestData.TenantId), default);
        Assert.NotNull(Assert.Single((await Options()).Packages).Promotion);

        var member = _w.Store.Seed(new Membership
        {
            MembershipId = Guid.NewGuid(),
            TenantId = TestData.TenantId,
            CompanyId = TestData.CompanyId,
            Status = Domain.Enums.MembershipStatus.ACTIVE,
            CreatedAt = TestData.Now.AddDays(-90),
            UpdatedAt = TestData.Now,
            Version = 3
        });
        _w.Store.Seed(new MembershipHistory
        {
            HistoryId = Guid.NewGuid(),
            MembershipId = member.MembershipId,
            EventType = "LEFT",
            ToStatus = Domain.Enums.MembershipStatus.CANCELLED,
            OccurredAt = TestData.Now.AddDays(-2)
        });
        _w.Store.Seed(new MembershipPackageSubscription
        {
            SubscriptionId = Guid.NewGuid(),
            MembershipId = member.MembershipId,
            PromotionId = promotion.PromotionId,
            Status = status,
            CreatedAt = TestData.Now.AddDays(purchaseDay)
        });

        Assert.Equal(visible, Assert.Single((await Options()).Packages).Promotion is not null);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task SuspendedCompanyCannotSeeMembershipOptions()
    {
        TestData.ApprovedBusiness(_w.Store);
        _w.Store.Rows<Company>().Single().Status = Domain.Enums.CompanyStatus.SUSPENDED;

        await Expect.Failure(() =>
            new GetMembershipOptionsQueryHandler(_w.Actions(), _w.Store, _w.Actor, _w.Tenants).Handle(new(TestData.CompanyId, TestData.TenantId), default),
            "COMPANY_NOT_ACTIVE", 409);
        Assert.Equal(0, _w.Store.Saves);
    }
}
