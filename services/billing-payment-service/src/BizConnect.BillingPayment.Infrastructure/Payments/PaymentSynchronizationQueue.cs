using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Payments;

public sealed class PaymentSynchronizationQueue(BillingPaymentDbContext db) : IPaymentSynchronizationQueue
{
    public async Task<IReadOnlyList<Guid>> DueAsync(DateTimeOffset cutoff, DateTimeOffset closedCutoff, int batchSize, CancellationToken ct)
    {
        batchSize = Math.Clamp(batchSize, 2, 50);
        var orders = db.PaymentIntents.AsNoTracking().Where(i => i.ProviderReference != null
            && System.Text.RegularExpressions.Regex.IsMatch(i.ProviderReference, "^[0-9]{1,16}$"));
        var active = await orders.Where(i => i.UpdatedAt <= cutoff
            && (i.Status == PaymentIntentStatus.CREATED || i.Status == PaymentIntentStatus.PENDING || i.ProviderSyncedAt == null
                || ((i.Status == PaymentIntentStatus.CANCELLED || i.Status == PaymentIntentStatus.EXPIRED)
                    && db.Invoices.Any(v => v.InvoiceId == i.InvoiceId && v.Status == InvoiceStatus.ISSUED && v.PaidAmount == 0))))
            .OrderBy(i => i.UpdatedAt).ThenBy(i => i.PaymentIntentId)
            .Select(i => i.PaymentIntentId).Take(batchSize).ToArrayAsync(ct);
        var closed = await orders.Where(i => i.UpdatedAt <= closedCutoff && !active.Contains(i.PaymentIntentId)
            && (i.Status == PaymentIntentStatus.SUCCEEDED || i.Status == PaymentIntentStatus.FAILED
                || i.Status == PaymentIntentStatus.CANCELLED || i.Status == PaymentIntentStatus.EXPIRED))
            .OrderBy(i => i.UpdatedAt).ThenBy(i => i.PaymentIntentId)
            .Select(i => i.PaymentIntentId).Take(batchSize).ToArrayAsync(ct);
        // Reserve capacity for closed orders too: a busy checkout queue must not hide late bank transfers.
        var activeCount = Math.Min(active.Length, batchSize - Math.Min(closed.Length, Math.Max(1, batchSize / 4)));
        return active.Take(activeCount).Concat(closed.Take(batchSize - activeCount)).ToArray();
    }
}
