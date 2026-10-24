using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class AssociationBillingOverviewTests
{
    [Fact]
    public async Task OnlyTheSameAssociationAdminCanReadItsOverview()
    {
        var tenant = Guid.NewGuid();
        var store = new Store();
        var identities = new[]
        {
            new BillingIdentity(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", Guid.NewGuid()),
            new BillingIdentity(Guid.NewGuid(), "SUPER_ADMIN", "SYSTEM", "PLATFORM", null),
            new BillingIdentity(Guid.NewGuid(), "CUSTOM_FINANCE", "CUSTOM", "TENANT", tenant),
            new BillingIdentity(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", Guid.NewGuid())
        };
        foreach (var identity in identities)
        {
            var actor = new BillingActor(); actor.SetVerifiedIdentity(identity);
            var error = await Assert.ThrowsAsync<BillingException>(() =>
                new AssociationBillingOverviewHandler(actor, store, TimeProvider.System).Handle(new(tenant), default));
            Assert.Equal(403, error.Status);
        }
        Assert.Equal(0, store.Calls);
        var authorized = new BillingActor();
        authorized.SetVerifiedIdentity(new(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", tenant));
        await new AssociationBillingOverviewHandler(authorized, store, TimeProvider.System).Handle(new(tenant), default);
        Assert.Equal(tenant, store.Tenant); Assert.Equal(1, store.Calls);
    }
    private sealed class Store : IAssociationBillingOverviewStore
    {
        public int Calls; public Guid Tenant;
        public Task<AssociationBillingOverview> ReadAsync(Guid tenantId, DateTimeOffset now, CancellationToken ct)
        { Calls++; Tenant = tenantId; return Task.FromResult(new AssociationBillingOverview(0, 0, 0, 0, now, [])); }
    }
}
