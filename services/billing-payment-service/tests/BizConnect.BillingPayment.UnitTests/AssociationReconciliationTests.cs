using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Domain.Enums;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class AssociationReconciliationTests
{
    [Fact]
    public void Missing_provider_snapshots_never_mean_a_match_and_partial_payment_cannot_hide_a_mismatch()
    {
        var noEvidence = Row([]); Assert.Equal("NOT_CHECKED", noEvidence.Assessment);
        var pending = Row([new(DateTimeOffset.UtcNow, PaymentIntentStatus.PENDING, "PENDING", 0, DateTimeOffset.UtcNow)]);
        Assert.Equal("MATCHED", pending.Assessment); Assert.Equal(InvoiceStatus.ISSUED, pending.Status);
        var partial = Row([new(DateTimeOffset.UtcNow, PaymentIntentStatus.PENDING, null, null, null),
            new(DateTimeOffset.UtcNow, PaymentIntentStatus.SUCCEEDED, "PAID", 100, DateTimeOffset.UtcNow)]);
        Assert.False(partial.ProviderSnapshotComplete);
        Assert.Contains("PROVIDER_AMOUNT_MISMATCH", partial.Differences); Assert.Equal("DISCREPANCY", partial.Assessment);
    }
    [Fact]
    public async Task Only_aa_in_its_verified_tenant_can_read_or_synchronize()
    {
        var actor = new BillingActor(); var store = new Store(); var sync = new Sync();
        var service = new AssociationPaymentReconciliation(actor, store, sync, TimeProvider.System);
        var tenant = Guid.NewGuid();
        actor.SetVerifiedIdentity(new(Guid.NewGuid(), "SUPER_ADMIN", "SYSTEM", "PLATFORM", null));
        Assert.Equal(403, (await Assert.ThrowsAsync<BillingException>(() => service.ListAsync(new(), default))).Status);
        actor.SetVerifiedIdentity(new(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", tenant));
        Assert.Equal(403, (await Assert.ThrowsAsync<BillingException>(() => service.ListAsync(new() { TenantId = Guid.NewGuid() }, default))).Status);
        await service.ListAsync(new(), default); Assert.Equal(tenant, store.LastTenant);
        Assert.Equal(404, (await Assert.ThrowsAsync<BillingException>(() => service.SynchronizeAsync(Guid.NewGuid(), null, default))).Status);
        Assert.Equal(0, sync.Calls);
        store.Visible = true; await service.SynchronizeAsync(Guid.NewGuid(), null, default);
        Assert.Equal(1, sync.Calls); Assert.Equal(tenant, sync.Tenant);
    }
    [Fact]
    public async Task Filters_reject_platform_revenue_and_unbounded_date_or_page_ranges()
    {
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", Guid.NewGuid()));
        var store = new Store(); var service = new AssociationPaymentReconciliation(actor, store, new Sync(), TimeProvider.System);
        foreach (var query in new PaymentReportQuery[] { new() { PageSize = 101 }, new() { Page = int.MaxValue },
            new() { SourceType = InvoiceSourceType.PLATFORM_SUBSCRIPTION }, new() { From = DateTimeOffset.UtcNow.AddYears(-2) } })
            Assert.Equal(400, (await Assert.ThrowsAsync<BillingException>(() => service.ListAsync(query, default))).Status);
        Assert.Null(store.LastTenant);
    }
    private static AssociationReconciliationRow Row(PayOsAttemptEvidence[] evidence) => new(Guid.NewGuid(), "TEST", Guid.NewGuid(),
        InvoiceSourceType.MEMBERSHIP_FEE, InvoiceStatus.ISSUED, 100, 0, 0, evidence);
    private sealed class Store : IAssociationReconciliationStore
    {
        public Guid? LastTenant; public bool Visible;
        public Task<Page<AssociationReconciliationRow>> ListAsync(AssociationReconciliationFilter filter, CancellationToken ct)
        { LastTenant = filter.TenantId; return Task.FromResult(new Page<AssociationReconciliationRow>([], 1, 20, 0)); }
        public Task<AssociationReconciliationRow?> FindAsync(Guid tenantId, Guid invoiceId, CancellationToken ct) => Task.FromResult<AssociationReconciliationRow?>(Visible ? Row([]) : null);
        public Task<IReadOnlyList<Guid>> AttemptIdsAsync(Guid tenantId, Guid invoiceId, CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>([Guid.NewGuid()]);
    }
    private sealed class Sync : IAssociationPaymentSynchronization
    { public int Calls; public Guid? Tenant;
      public Task SynchronizeAsync(Guid tenantId, Guid intentId, CancellationToken ct) { Calls++; Tenant = tenantId; return Task.CompletedTask; } }
}
