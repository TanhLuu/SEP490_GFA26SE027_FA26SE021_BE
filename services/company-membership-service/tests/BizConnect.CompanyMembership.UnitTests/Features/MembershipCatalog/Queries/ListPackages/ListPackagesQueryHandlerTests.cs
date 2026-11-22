using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListPackages;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipCatalog.Queries.ListPackages;

public sealed class ListPackagesQueryHandlerTests
{
    private readonly MembershipCatalogWorld _world = new();

    private Task<MembershipPage<MembershipPackageView>> Handle(ActiveStatus? status = null, int page = 1, int size = 20) =>
        new ListPackagesQueryHandler(_world.Actions(), _world.Actor, new FakeMemberships(_world.Store)).Handle(new(TestData.TenantId, status, page, size), default);

    [Fact]
    public async Task ReturnsPackagesForAssociation()
    {
        _world.Store.Seed(new MembershipPackage
        {
            PackageId = Guid.NewGuid(),
            TenantId = TestData.TenantId,
            Name = "Gold Package",
            Code = "GOLD",
            Description = "Gold membership tier",
            Price = 1_000_000,
            BillingCycle = "YEARLY",
            Status = ActiveStatus.ACTIVE,
            CreatedAt = TestData.Now,
            UpdatedAt = TestData.Now
        });

        var result = await Handle();

        Assert.Single(result.Items);
    }

    [Fact]
    public async Task InvalidPageThrows()
    {
        await Expect.Failure(() => Handle(page: 0), "INVALID_PAGINATION");
    }
}
