using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
namespace BizConnect.BillingPayment.Application.Finance;
public sealed class ReceiptService(IFinancialStore store, IPaymentStore payments, IBillingActor actor, TimeProvider clock)
{
    // Internal repair port. No user-facing command can issue a receipt.
    public async Task<ReceiptView> IssueAutomaticallyAsync(Guid invoiceId, Guid transactionId, CancellationToken ct) =>
        await store.InRequestAsync(transactionId, async () =>
        {
            await store.LockInvoiceAsync(invoiceId, ct);
            var invoice = await store.InvoiceAsync(invoiceId, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
            var payment = await store.TransactionAsync(transactionId, ct) ?? throw new BillingException(404, "TRANSACTION_NOT_FOUND");
            FinancialRules.Payment(invoice, payment);
            var intent = await payments.IntentAsync(payment.PaymentIntentId!.Value, ct);
            BillingActor.Require(intent?.Status == BizConnect.BillingPayment.Domain.Enums.PaymentIntentStatus.SUCCEEDED, 422, "PAYMENT_NOT_VERIFIED");
            var candidate = FinancialRules.AutomaticReceipt(invoice, payment, intent?.InvoiceId ?? Guid.Empty, clock.GetUtcNow());
            BillingActor.Require(await payments.AllocatedAsync(invoiceId, ct) == invoice.PaidAmount, 409, "INVOICE_ALLOCATION_INVARIANT_VIOLATION");
            var previous = await store.ReceiptByTransactionAsync(transactionId, ct);
            if (previous is not null) return FinancialRules.View(previous);
            store.Add(candidate);
            await store.SaveAsync(ct);
            return FinancialRules.View(candidate);
        }, ct);
    public async Task<ReceiptView> GetAsync(Guid id,CancellationToken ct){
        var receipt=await store.ReceiptAsync(id,ct)??throw new BillingException(404,"RECEIPT_NOT_FOUND");
        var invoice=await store.InvoiceAsync(receipt.InvoiceId,ct)??throw new BillingException(404,"INVOICE_NOT_FOUND");
        PaymentRules.Access(actor.Identity,invoice,false);
return FinancialRules.View(receipt);
    }
    public async Task<IReadOnlyList<ReceiptView>> ListAsync(Guid invoiceId,CancellationToken ct){
        var invoice=await store.InvoiceAsync(invoiceId,ct)??throw new BillingException(404,"INVOICE_NOT_FOUND");
        PaymentRules.Access(actor.Identity,invoice,false);
return (await store.ReceiptsAsync(invoiceId,ct)).Select(FinancialRules.View).ToArray();
    }
}
