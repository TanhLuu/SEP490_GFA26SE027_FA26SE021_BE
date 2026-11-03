using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using MediatR;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Receipts;
public sealed class ReceiptsQueryHandler(IFinancialStore storeFinancialStore, IBillingActor actor) : IRequestHandler<ReceiptsQuery, IReadOnlyList<ReceiptView>>
{
    public async Task<IReadOnlyList<ReceiptView>> Handle(ReceiptsQuery command, CancellationToken ct)
    {
        var invoiceId = command.InvoiceId;
        var invoice = await storeFinancialStore.InvoiceAsync(invoiceId, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
        PaymentRules.Access(actor.Identity, invoice, false);
        return (await storeFinancialStore.ReceiptsAsync(invoiceId, ct)).Select(FinancialRules.View).ToArray();
    }
}
