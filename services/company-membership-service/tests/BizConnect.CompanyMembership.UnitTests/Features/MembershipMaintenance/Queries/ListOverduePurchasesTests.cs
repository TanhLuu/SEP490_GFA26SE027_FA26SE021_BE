using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Queries.ListOverduePurchases;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipMaintenance.Queries;

// FN-028-05 Apply verified billing and maintain membership terms
public sealed class ListOverduePurchasesTests
{
    private readonly FakeCompanyStore _store=new();

    [Fact, UnitCase("FN-028-05", "UTCID10", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN028_05_UTCID10_ReturnsMaintenanceCandidates()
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
