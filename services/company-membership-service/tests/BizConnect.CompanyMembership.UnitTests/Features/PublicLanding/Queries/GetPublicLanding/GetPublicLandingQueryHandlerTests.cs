using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
using BizConnect.CompanyMembership.Application.Features.PublicLanding;
using BizConnect.CompanyMembership.Application.Features.PublicLanding.Queries.GetPublicLanding;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.PublicLanding.Queries.GetPublicLanding;

public sealed class GetPublicLandingQueryHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();
    private readonly TestClock _clock = new();

    private Task<PublicLandingView> Handle(Guid tenant, int limit = 6)
    {
        var promoActions = new MembershipPromotionActions(_store, _actor, _clock, _store);
        return new GetPublicLandingQueryHandler(promoActions, new FakePublicLanding(_store)).Handle(new(tenant, limit), default);
    }

    [Fact]
    public async Task ReturnsPublicLandingView()
    {
        _store.Seed(new MembershipPackage
        {
            PackageId = Guid.NewGuid(),
            TenantId = TestData.TenantId,
            Name = "Gold Package",
            Code = "GOLD",
            Description = "Gold package",
            Price = 1_000_000,
            BillingCycle = "YEARLY",
            Status = ActiveStatus.ACTIVE,
            CreatedAt = TestData.Now,
            UpdatedAt = TestData.Now
        });

        var result = await Handle(TestData.TenantId);

        Assert.NotNull(result);
        Assert.Single(result.Packages);
    }

    [Fact]
    public async Task EmptyLandingViewReturnsEmptyPackages()
    {
        var result = await Handle(Guid.NewGuid());

        Assert.NotNull(result);
        Assert.Empty(result.Packages);
    }
}
