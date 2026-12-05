using BizConnect.BillingPayment.Domain.Entities;
using static BizConnect.BillingPayment.Application.Features.Invoices.InvoiceUseCaseRules;

namespace BizConnect.BillingPayment.Application.Features.Invoices;

/// <summary>An invoice with its description and status history, for every invoice detail view.</summary>
public sealed class InvoiceDetailActions(IInvoiceStore store, BizConnect.BillingPayment.Application.Features.EventFeeRefunds.IEventFeeRefundStore? refunds = null)
{
    public async Task<InvoiceDetail> DetailAsync(Invoice invoice, CancellationToken ct)
    {
        var history = await store.HistoryAsync(invoice.InvoiceId, ct);
        var view = (await BizConnect.BillingPayment.Application.Features.EventFeeRefunds.EventFeeRefundRules.WithRefundsAsync(refunds, [View(invoice)], ct))[0];
        return new(view,
            history.Select(x => new InvoiceHistoryView(x.InvoiceStatusHistoryId, x.FromStatus, x.ToStatus, x.Reason, x.ChangedByType, x.ChangedById, x.ChangedAt)).ToArray());
    }
}
