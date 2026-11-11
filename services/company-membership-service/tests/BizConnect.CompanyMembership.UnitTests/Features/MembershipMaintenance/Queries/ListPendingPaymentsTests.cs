using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Queries.ListPendingPayments;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipMaintenance.Queries;

// FN-028-01 Purchase, renew, change package immediately or apply a prepaid term
public sealed class ListPendingPaymentsTests
{
    private readonly FakeCompanyStore _store=new();

    [Fact, UnitCase("FN-028-01", "UTCID17", "N", Pre = "One pending purchase with an invoice", Input = "List pending payments",
        Return = "That purchase returned", Exception = "None")]
    public async Task FN028_01_UTCID17_ReturnsMaintenanceCandidates()
    {
        var id = Guid.NewGuid();
        _store.Seed(new MembershipPackageSubscription { SubscriptionId = id, MembershipId = Guid.NewGuid(), Status = PackageSubscriptionStatus.PENDING, BillingInvoiceId = Guid.NewGuid(), DueAt = TestData.Now, CreatedAt = TestData.Now });
        var source = new FakeMaintenance(_store);

        var result = await new ListPendingPaymentsQueryHandler(source).Handle(new(0), default);

        Assert.Equal(id, Assert.Single(result));
        Assert.Single(source.Calls);
        Assert.Equal(0, _store.Saves);
    }
}
