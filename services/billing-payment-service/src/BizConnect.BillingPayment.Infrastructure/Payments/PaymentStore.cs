using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Configuration;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Payments;

public sealed class PaymentStore(BillingPaymentDbContext db, IPaymentProviderSelection? selection = null) : IPaymentStore
{
    public Task<T> InRequestAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct)
    {
        // Each post-I/O transaction reloads committed state; stale tracked snapshots cannot overwrite IPN settlement.
        db.ChangeTracker.Clear();
        return BillingTransactions.RunAsync(db, "billing-payment-request:" + key.ToString("D"), action, ct);
    }
    public async Task<IReadOnlyList<Invoice>> EventFeeInvoicesAsync(Guid tenant, IReadOnlyList<Guid> registrations, CancellationToken ct) =>
        await db.Invoices.AsNoTracking().Where(i => i.TenantId == tenant && i.SourceType == InvoiceSourceType.EVENT_FEE && registrations.Contains(i.SourceId)).ToArrayAsync(ct);
    public async Task<IReadOnlyList<PaymentIntent>> InvoiceIntentsAsync(Guid invoice, CancellationToken ct) =>
        await db.PaymentIntents.Where(i => i.InvoiceId == invoice).OrderBy(i => i.PaymentIntentId).ToArrayAsync(ct);
    public Task<Receipt?> ReceiptByTransactionAsync(Guid id, CancellationToken ct) =>
        db.Receipts.SingleOrDefaultAsync(x => x.PaymentTransactionId == id, ct);
    public void AddReceipt(Receipt receipt) => db.Receipts.Add(receipt);
    public Task LockInvoiceAsync(Guid id, CancellationToken ct) => BillingTransactions.LockAsync(db, "billing-invoice:" + id.ToString("D"), ct);
    public Task LockProviderTransactionAsync(string id, CancellationToken ct) => BillingTransactions.LockAsync(db, "billing-provider-transaction:" + id, ct);
    public Task<Invoice?> InvoiceAsync(Guid id, CancellationToken ct) => db.Invoices.SingleOrDefaultAsync(x => x.InvoiceId == id, ct);
    public Task<PaymentIntent?> ByRequestAsync(Guid id, CancellationToken ct) => db.PaymentIntents.SingleOrDefaultAsync(x => x.ClientRequestId == id, ct);
    public Task<PaymentIntent?> IntentAsync(Guid id, CancellationToken ct) => db.PaymentIntents.AsNoTracking().SingleOrDefaultAsync(x => x.PaymentIntentId == id, ct);
    public Task<PaymentIntent?> ByOrderAsync(string order, CancellationToken ct) => db.PaymentIntents.AsNoTracking().SingleOrDefaultAsync(x => x.ProviderReference == order, ct);
    public Task<PaymentChannel?> ChannelAsync(CancellationToken ct) => PaymentChannels.CanonicalAsync(db, selection?.Canonical ?? PaymentProvider.PAYOS, ct);
    public Task<PaymentChannel?> ChannelByIdAsync(Guid id, CancellationToken ct) =>
        db.PaymentChannels.AsNoTracking().SingleOrDefaultAsync(x => x.PaymentChannelId == id, ct);
    public Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, CancellationToken ct) =>
        db.TenantPaymentConfigurations.AsNoTracking().SingleOrDefaultAsync(x => x.TenantPaymentConfigurationId == id, ct);
    public async Task<TenantPaymentConfiguration?> DefaultForTenantAsync(Guid tenant, CancellationToken ct)
    {
        await BillingTransactions.LockAsync(db, BillingTransactions.TenantKey(tenant), ct);
        var defaults = await db.TenantPaymentConfigurations.AsNoTracking().Where(x => x.TenantId == tenant &&
            x.IsDefault && x.Status == ActiveStatus.ACTIVE).Take(2).ToArrayAsync(ct);
        if (defaults.Length > 1) throw new BizConnect.BillingPayment.Application.Configuration.BillingException(409,"TENANT_PAYMENT_SELECTION_AMBIGUOUS");
        return defaults.SingleOrDefault();
    }
    public Task<PaymentTransaction?> TransactionAsync(string id, CancellationToken ct) =>
        db.PaymentTransactions.SingleOrDefaultAsync(x => x.ProviderTransactionId == id, ct);
    public Task<PaymentWebhookEvent?> WebhookAsync(PaymentProvider provider, string eventId, CancellationToken ct) =>
        db.PaymentWebhookEvents.SingleOrDefaultAsync(x => x.ProviderCode == provider && x.ProviderEventId == eventId, ct);
    public async Task<decimal> AllocatedAsync(Guid invoice, CancellationToken ct) =>
        await db.PaymentAllocations.Where(x => x.InvoiceId == invoice && db.PaymentTransactions.Any(t =>
            t.PaymentTransactionId == x.PaymentTransactionId && t.TransactionType == TransactionType.PAYMENT && t.Status == PaymentTransactionStatus.SUCCEEDED))
            .SumAsync(x => x.AllocatedAmount, ct);
    public void AddIntent(PaymentIntent intent) => db.PaymentIntents.Add(intent);
    public void AddTransaction(PaymentTransaction transaction, PaymentAllocation allocation)
    { db.PaymentTransactions.Add(transaction); db.PaymentAllocations.Add(allocation); }
    public void AddWebhook(PaymentWebhookEvent webhook) => db.PaymentWebhookEvents.Add(webhook);
    public void AddTransition(InvoiceStatusHistory history, OutboxMessage outgoing)
    { db.InvoiceStatusHistories.Add(history); db.OutboxMessages.Add(outgoing); }
    public async Task SaveAsync(CancellationToken ct) => await db.SaveChangesAsync(ct);
}
