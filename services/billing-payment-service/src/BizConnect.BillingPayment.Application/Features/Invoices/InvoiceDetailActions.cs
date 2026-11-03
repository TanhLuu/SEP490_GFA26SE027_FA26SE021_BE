using BizConnect.BillingPayment.Domain.Entities;
using static BizConnect.BillingPayment.Application.Features.Invoices.InvoiceUseCaseRules;

namespace BizConnect.BillingPayment.Application.Features.Invoices;

/// <summary>An invoice with its lines and status history, for every invoice detail view.</summary>
public sealed class InvoiceDetailActions(IInvoiceStore store)
{
    public async Task<InvoiceDetail> DetailAsync(Invoice invoice, CancellationToken ct)
    {
        var lines = await store.LinesAsync(invoice.InvoiceId, ct);
        var history = await store.HistoryAsync(invoice.InvoiceId, ct);
        return new(View(invoice),
            lines.Select(x => new InvoiceLineView(x.InvoiceLineId, x.DescriptionSnapshot, x.Quantity, x.UnitPrice, x.Amount, x.SourceType, x.SourceId)).ToArray(),
            history.Select(x => new InvoiceHistoryView(x.InvoiceStatusHistoryId, x.FromStatus, x.ToStatus, x.Reason, x.ChangedByType, x.ChangedById, x.ChangedAt)).ToArray());
    }
}
