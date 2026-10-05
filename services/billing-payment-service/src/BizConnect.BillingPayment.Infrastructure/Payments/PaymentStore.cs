using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Configuration;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Payments;

public sealed class PaymentStore(BillingPaymentDbContext db) : IPaymentStore
{
    public Task<T> InRequestAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct)
    {
        // Each post-I/O transaction reloads committed state; stale tracked snapshots cannot overwrite IPN settlement.
        db.ChangeTracker.Clear();
        return BillingTransactions.RunAsync(db, "billing-payment-request:" + key.ToString("D"), action, ct);
    }
    public Task LockInvoiceAsync(Guid id, CancellationToken ct) => BillingTransactions.LockAsync(db, "billing-invoice:" + id.ToString("D"), ct);
    public Task LockProviderTransactionAsync(string id, CancellationToken ct) => BillingTransactions.LockAsync(db, "billing-momo-transaction:" + id, ct);
    public Task<Invoice?> InvoiceAsync(Guid id, CancellationToken ct) => db.Invoices.SingleOrDefaultAsync(x => x.InvoiceId == id, ct);
    public Task<PaymentIntent?> ByRequestAsync(Guid id, CancellationToken ct) => db.PaymentIntents.SingleOrDefaultAsync(x => x.ClientRequestId == id, ct);
    public Task<PaymentIntent?> IntentAsync(Guid id, CancellationToken ct) => db.PaymentIntents.AsNoTracking().SingleOrDefaultAsync(x => x.PaymentIntentId == id, ct);
    public Task<PaymentIntent?> ByOrderAsync(string order, CancellationToken ct) => db.PaymentIntents.AsNoTracking().SingleOrDefaultAsync(x => x.ProviderReference == order, ct);
    public Task<PaymentChannel?> ChannelAsync(CancellationToken ct) => db.PaymentChannels.AsNoTracking().SingleOrDefaultAsync(x =>
        x.Code == "MOMO" && x.ProviderCode == PaymentProvider.MOMO && x.ChannelType == PaymentChannelType.ONLINE_GATEWAY, ct);
    public Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, CancellationToken ct) =>
        db.TenantPaymentConfigurations.AsNoTracking().SingleOrDefaultAsync(x => x.TenantPaymentConfigurationId == id, ct);
    public async Task<TenantPaymentConfiguration?> DefaultAsync(Guid tenant, Guid channel, CancellationToken ct)
    {
        await BillingTransactions.LockAsync(db, BillingTransactions.TenantKey(tenant), ct);
        return await db.TenantPaymentConfigurations.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant &&
            x.PaymentChannelId == channel && x.IsDefault && x.Status == ActiveStatus.ACTIVE, ct);
    }
    public Task<PaymentTransaction?> TransactionAsync(string id, CancellationToken ct) =>
        db.PaymentTransactions.SingleOrDefaultAsync(x => x.ProviderTransactionId == id, ct);
    public Task<PaymentWebhookEvent?> WebhookAsync(string eventId, CancellationToken ct) =>
        db.PaymentWebhookEvents.SingleOrDefaultAsync(x => x.ProviderCode == PaymentProvider.MOMO && x.ProviderEventId == eventId, ct);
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
