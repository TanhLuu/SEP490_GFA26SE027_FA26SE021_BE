using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Payments;
namespace BizConnect.BillingPayment.Application.Finance;

// Safe discovery for receipt commands; never accepts provider status or financial overrides.
public sealed class FinancialHistoryService(IFinancialStore store, IBillingActor actor)
{
    public async Task<Page<TransactionView>> GetAsync(Guid invoiceId, int pageNumber, int pageSize, CancellationToken ct)
    {
        BillingActor.Require(pageNumber > 0 && pageNumber <= 1000000 && pageSize is >= 1 and <= 100, 400, "INVALID_PAGE");
        var invoice = await store.InvoiceAsync(invoiceId, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
        PaymentRules.Access(actor.Identity, invoice, false);
        var page = await store.TransactionsAsync(invoiceId, pageNumber, pageSize, ct);
        return new(page.Items.Select(x => new TransactionView(x.PaymentTransactionId, x.TransactionType, x.Amount, x.Status, x.OccurredAt, x.VerifiedAt)).ToArray(), page.PageNumber, page.PageSize, page.Total);
    }

    /// <summary>Every checkout of the invoice, newest first; readable by whoever may read the invoice.</summary>
    public async Task<IReadOnlyList<PaymentAttemptView>> AttemptsAsync(Guid invoiceId, CancellationToken ct)
    {
        var invoice = await store.InvoiceAsync(invoiceId, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
        PaymentRules.Access(actor.Identity, invoice, false);
        return await store.PaymentAttemptsAsync(invoiceId, ct);
    }
}
