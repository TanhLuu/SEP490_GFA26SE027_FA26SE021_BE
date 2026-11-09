using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using BizConnect.BillingPayment.Application.Common;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Receipts.Commands.ReceiptIssueAutomatically;
public sealed class ReceiptIssueAutomaticallyCommandHandler(IFinancialStore storeFinancialStore, IPaymentStore paymentsPaymentStore, IPaymentSettlementStore paymentsPaymentSettlementStore, TimeProvider clock) : IRequestHandler<ReceiptIssueAutomaticallyCommand, ReceiptView>
{
    public async Task<ReceiptView> Handle(ReceiptIssueAutomaticallyCommand command, CancellationToken ct)
    {
        var invoiceId = command.invoiceId;
        var transactionId = command.transactionId;
        return await storeFinancialStore.InRequestAsync(transactionId, async () =>
        {
            await storeFinancialStore.LockInvoiceAsync(invoiceId, ct);
            var invoice = await storeFinancialStore.InvoiceAsync(invoiceId, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
            var payment = await storeFinancialStore.TransactionAsync(transactionId, ct) ?? throw new BillingException(404, "TRANSACTION_NOT_FOUND");
            FinancialRules.Payment(payment);
            var intent = await paymentsPaymentStore.IntentAsync(payment.PaymentIntentId!.Value, ct);
            BillingActor.Require(intent?.InvoiceId == payment.InvoiceId && intent.Status == BizConnect.BillingPayment.Domain.Enums.PaymentIntentStatus.SUCCEEDED, 422, "PAYMENT_NOT_VERIFIED");
            var candidate = FinancialRules.AutomaticReceipt(invoice, payment, intent?.InvoiceId ?? Guid.Empty, clock.GetUtcNow());
            BillingActor.Require(await paymentsPaymentSettlementStore.ReceivedAsync(invoiceId, ct) == invoice.PaidAmount, 409, "INVOICE_PAYMENT_INVARIANT_VIOLATION");
            var previous = await storeFinancialStore.ReceiptByTransactionAsync(transactionId, ct);
            if (previous is not null)
                return FinancialRules.View(previous);
            storeFinancialStore.Add(candidate);
            await storeFinancialStore.SaveAsync(ct);
            return FinancialRules.View(candidate);
        }, ct);
    }
}
