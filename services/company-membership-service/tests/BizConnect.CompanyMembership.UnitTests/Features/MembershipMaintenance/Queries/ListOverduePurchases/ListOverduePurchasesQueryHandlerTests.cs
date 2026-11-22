using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Queries.ListOverduePurchases;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipMaintenance.Queries.ListOverduePurchases;

public sealed class ListOverduePurchasesQueryHandlerTests
{
    private readonly FakeCompanyStore _store=new();

    [Fact]
    public async Task ReturnsMaintenanceCandidates()
    {
        var id = Guid.NewGuid();
        _store.Seed(new MembershipPackageSubscription { SubscriptionId = id, MembershipId = Guid.NewGuid(), Status = PackageSubscriptionStatus.PENDING, BillingInvoiceId = Guid.NewGuid(), DueAt = TestData.Now, CreatedAt = TestData.Now });
        var source = new FakeMaintenance(_store);

        var result = await new ListOverduePurchasesQueryHandler(source).Handle(new(TestData.Now, Array.Empty<Guid>()), default);

        Assert.Equal(id, Assert.Single(result));
        Assert.Single(source.Calls);
        Assert.Equal(0, _store.Saves);
    }
}
