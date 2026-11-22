using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.InvoiceReceipt;
/// <summary>The receipt issued automatically for the invoice's verified payment; payer and payee only.</summary>
public sealed class InvoiceReceiptQueryHandler(IFinancialStore invoices, IFinancialHistoryStore history, IBillingActor actor) : IRequestHandler<InvoiceReceiptQuery, ReceiptView>
{
    public async Task<ReceiptView> Handle(InvoiceReceiptQuery request, CancellationToken ct)
    {
        var invoice = await invoices.InvoiceAsync(request.InvoiceId, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
        PaymentRules.Access(actor.Identity, invoice, false);
        var receipt = await history.InvoiceReceiptAsync(invoice.InvoiceId, ct) ?? throw new BillingException(404, "RECEIPT_NOT_FOUND");
        return FinancialRules.View(receipt);
    }
}
