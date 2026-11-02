using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using MediatR;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Receipt;
public sealed class ReceiptQueryHandler(IFinancialStore storeFinancialStore, IBillingActor actor) : IRequestHandler<ReceiptQuery, ReceiptView>
{
    public async Task<ReceiptView> Handle(ReceiptQuery command, CancellationToken ct)
    {
        var id = command.Id;
        var receipt = await storeFinancialStore.ReceiptAsync(id, ct) ?? throw new BillingException(404, "RECEIPT_NOT_FOUND");
        var invoice = await storeFinancialStore.InvoiceAsync(receipt.InvoiceId, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
        PaymentRules.Access(actor.Identity, invoice, false);
        return FinancialRules.View(receipt);
    }
}
