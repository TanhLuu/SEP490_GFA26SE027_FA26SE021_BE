using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetMembershipOptions;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipCatalog.Queries.GetMembershipOptions;

public sealed class GetMembershipOptionsQueryHandlerTests
{
    private readonly MembershipCatalogWorld _w = new();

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
        var promotion = _w.Store.Seed(new MembershipPackagePromotion { PromotionId = Guid.NewGuid(), TenantId = TestData.TenantId, PackageId = package.PackageId, Name = "Ưu đãi",
            DiscountType = Domain.Enums.PromotionDiscountType.PERCENT, DiscountValue = 10, AppliesToNewPurchase = true, AppliesToRenewal = true,
            StartsAt = TestData.Now.AddDays(-7), EndsAt = TestData.Now.AddDays(30), CreatedAt = TestData.Now.AddDays(-8), UpdatedAt = TestData.Now.AddDays(-8) });
        Task<Application.Features.MembershipCatalog.MembershipOptions> Options() => new GetMembershipOptionsQueryHandler(_w.Actions(), _w.Store, _w.Actor, _w.Tenants).Handle(new(TestData.CompanyId, TestData.TenantId), default);
        Assert.NotNull(Assert.Single((await Options()).Packages).Promotion);

        var member = _w.Store.Seed(new Membership
        {
            MembershipId = Guid.NewGuid(), TenantId = TestData.TenantId, CompanyId = TestData.CompanyId,
            Status = Domain.Enums.MembershipStatus.ACTIVE, CreatedAt = TestData.Now.AddDays(-90),
            UpdatedAt = TestData.Now, Version = 3
        });
        _w.Store.Seed(new MembershipHistory
        {
            HistoryId = Guid.NewGuid(), MembershipId = member.MembershipId, EventType = "LEFT",
            ToStatus = Domain.Enums.MembershipStatus.CANCELLED, OccurredAt = TestData.Now.AddDays(-2)
        });
        _w.Store.Seed(new MembershipPackageSubscription
        {
            SubscriptionId = Guid.NewGuid(), MembershipId = member.MembershipId,
            PromotionId = promotion.PromotionId, Status = status, CreatedAt = TestData.Now.AddDays(purchaseDay)
        });

        Assert.Equal(visible, Assert.Single((await Options()).Packages).Promotion is not null);
    }

    [Theory]
    [InlineData(100L, 10L)]
    [InlineData(3L, 3L)]
    [InlineData(0L, 0L)]
    public async Task MobileOptionsShowTheQuestionsAllowedByThePlatform(long ceiling, long expected)
    {
        TestData.ApprovedBusiness(_w.Store);
        TestData.Package(_w.Store);
        var quota = new FakePlatformQuota { Questions = ceiling };

        var result = await new GetMembershipOptionsQueryHandler(_w.Actions(), _w.Store, _w.Actor, _w.Tenants, quota)
            .Handle(new(TestData.CompanyId, TestData.TenantId), default);

        var offer = Assert.Single(result.Packages);
        Assert.Equal((10L, expected), (offer.AiQuestionsPerMonth, offer.EffectiveAiQuestionsPerMonth));
        Assert.Equal(("questions", TestData.TenantId), Assert.Single(quota.Calls));
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task PackageWithoutItsOwnLimitUsesThePlatformCeiling()
    {
        TestData.ApprovedBusiness(_w.Store);
        var package = TestData.Package(_w.Store);
        var version = await _w.Store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == package.CurrentVersionId, default);
        version!.AiQuestionsPerMonth = null;

        var result = await new GetMembershipOptionsQueryHandler(_w.Actions(), _w.Store, _w.Actor, _w.Tenants,
            new FakePlatformQuota { Questions = 30 }).Handle(new(TestData.CompanyId, TestData.TenantId), default);

        var offer = Assert.Single(result.Packages);
        Assert.Null(offer.AiQuestionsPerMonth);
        Assert.Equal(30L, offer.EffectiveAiQuestionsPerMonth);
    }

    [Fact]
    public async Task OptionsRemainAvailableWhenThePlatformCeilingCannotBeRead()
    {
        TestData.ApprovedBusiness(_w.Store);
        TestData.Package(_w.Store);

        var result = await new GetMembershipOptionsQueryHandler(_w.Actions(), _w.Store, _w.Actor, _w.Tenants,
            new FakePlatformQuota { Failure = new HttpRequestException() }).Handle(new(TestData.CompanyId, TestData.TenantId), default);

        var offer = Assert.Single(result.Packages);
        Assert.Equal(10L, offer.AiQuestionsPerMonth);
        Assert.Null(offer.EffectiveAiQuestionsPerMonth);
    }
}
