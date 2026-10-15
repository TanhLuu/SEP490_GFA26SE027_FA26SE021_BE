using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class PaymentAttemptsTests
{
    private static readonly Guid Tenant = Guid.NewGuid();
    private static readonly Guid Company = Guid.NewGuid();
    private static readonly Invoice MembershipInvoice = new()
    {
        InvoiceId = Guid.NewGuid(), TenantId = Tenant, PayerType = PayerType.COMPANY, PayerId = Company,
        PayeeType = PayeeType.TENANT, PayeeId = Tenant, SourceType = InvoiceSourceType.MEMBERSHIP_FEE
    };

    private static FinancialHistoryService Service(Store store, string role, string scope, Guid? scopeId)
    {
        var actor = new BillingActor();
        actor.SetVerifiedIdentity(new(Guid.NewGuid(), role, "SYSTEM", scope, scopeId));
        return new(store, actor);
    }

    [Fact]
    public async Task InvoiceReadersSeeEveryAttempt_OthersAreRefusedBeforeAnyRead()
    {
        var store = new Store();
        Assert.Equal(2, (await Service(store, "SUPER_ADMIN", "PLATFORM", null).AttemptsAsync(MembershipInvoice.InvoiceId, default)).Count);
        Assert.Equal(2, (await Service(store, "ASSOCIATION_ADMIN", "TENANT", Tenant).AttemptsAsync(MembershipInvoice.InvoiceId, default)).Count);
        Assert.Equal(2, (await Service(store, "BUSINESS_OWNER", "COMPANY", Company).AttemptsAsync(MembershipInvoice.InvoiceId, default)).Count);
        var reads = store.AttemptReads;
        foreach (var (role, scope, id) in new[] { ("ASSOCIATION_ADMIN", "TENANT", Guid.NewGuid()), ("BUSINESS_OWNER", "COMPANY", Guid.NewGuid()) })
            Assert.Equal(403, (await Assert.ThrowsAsync<BillingException>(() =>
                Service(store, role, scope, id).AttemptsAsync(MembershipInvoice.InvoiceId, default))).Status);
        Assert.Equal(reads, store.AttemptReads);
        Assert.Equal(404, (await Assert.ThrowsAsync<BillingException>(() =>
            Service(store, "SUPER_ADMIN", "PLATFORM", null).AttemptsAsync(Guid.NewGuid(), default))).Status);
    }

    private sealed class Store : IFinancialStore
    {
        public int AttemptReads;
        public Task<Invoice?> InvoiceAsync(Guid id, CancellationToken ct) =>
            Task.FromResult(id == MembershipInvoice.InvoiceId ? MembershipInvoice : null);
        public Task<IReadOnlyList<PaymentAttemptView>> PaymentAttemptsAsync(Guid invoiceId, CancellationToken ct)
        {
            AttemptReads++;
            var now = DateTimeOffset.UtcNow;
            return Task.FromResult<IReadOnlyList<PaymentAttemptView>>([
                new(Guid.NewGuid(), 100, PaymentIntentStatus.SUCCEEDED, PaymentProvider.PAYOS, "1002", now, now, now),
                new(Guid.NewGuid(), 100, PaymentIntentStatus.FAILED, PaymentProvider.PAYOS, "1001", now, now, null)]);
        }
        public Task<T> InRequestAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct) => action();
        public Task LockInvoiceAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
        public Task<PaymentTransaction?> TransactionAsync(Guid id, CancellationToken ct) => Task.FromResult<PaymentTransaction?>(null);
        public Task<Page<PaymentTransaction>> TransactionsAsync(Guid invoiceId, int page, int size, CancellationToken ct) =>
            Task.FromResult(new Page<PaymentTransaction>([], page, size, 0));
        public Task<Receipt?> ReceiptAsync(Guid id, CancellationToken ct) => Task.FromResult<Receipt?>(null);
        public Task<Receipt?> ReceiptByTransactionAsync(Guid id, CancellationToken ct) => Task.FromResult<Receipt?>(null);
        public Task<IReadOnlyList<Receipt>> ReceiptsAsync(Guid invoice, CancellationToken ct) => Task.FromResult<IReadOnlyList<Receipt>>([]);
        public void Add(object entity) { }
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
