using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Domain.Enums;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class PaymentAdministrationTests
{
    [Fact]
    public async Task Only_verified_platform_sa_can_read_journal()
    {
        var actor = new BillingActor(); var store = new Store();
        var service = new PaymentAdministrationService(actor, store, TimeProvider.System);
        Assert.Equal(401, (await Assert.ThrowsAsync<BillingException>(() => service.TransactionsAsync(new(), default))).Status);
        foreach (var role in new[] { "ASSOCIATION_ADMIN", "BUSINESS_OWNER", "SUPER_ADMIN" })
        {
            actor.SetVerifiedIdentity(new(Guid.NewGuid(), role, "SYSTEM", "TENANT", Guid.NewGuid()));
            Assert.Equal(403, (await Assert.ThrowsAsync<BillingException>(() => service.TransactionsAsync(new(), default))).Status);
            Assert.Null(store.Last);
        }
    }
    [Fact]
    public async Task Sa_filters_are_bounded_and_do_not_impose_a_tenant_scope()
    {
        var tenant = Guid.NewGuid(); var actor = new BillingActor(); var store = new Store();
        var service = new PaymentAdministrationService(actor, store, TimeProvider.System);
        actor.SetVerifiedIdentity(new(Guid.NewGuid(), "SUPER_ADMIN", "SYSTEM", "PLATFORM", null));
        await service.TransactionsAsync(new(), default);
        Assert.Null(store.Last!.TenantId);
        await service.TransactionsAsync(new() { TenantId = tenant, Status = PaymentTransactionStatus.SUCCEEDED,
            SourceType = InvoiceSourceType.EVENT_FEE }, default);
        Assert.Equal(tenant, store.Last!.TenantId); Assert.Equal(PaymentTransactionStatus.SUCCEEDED, store.Last.Status);
        Assert.Equal(InvoiceSourceType.EVENT_FEE, store.Last.SourceType);
        foreach (var query in new PaymentReportQuery[] { new() { PageSize = 101 }, new() { Page = int.MaxValue },
            new() { From = DateTimeOffset.UtcNow.AddYears(-2) }, new() { TenantId = Guid.Empty },
            new() { Status = (PaymentTransactionStatus)99 } })
            Assert.Equal(400, (await Assert.ThrowsAsync<BillingException>(() => service.TransactionsAsync(query, default))).Status);
    }
    private sealed class Store : IPaymentAdministrationStore
    {
        public PaymentReportFilter? Last;
        public Task<Page<TransactionLogRow>> TransactionsAsync(PaymentReportFilter filter, CancellationToken ct) { Last = filter; return Task.FromResult(new Page<TransactionLogRow>([], 1, 20, 0)); }
    }
}
