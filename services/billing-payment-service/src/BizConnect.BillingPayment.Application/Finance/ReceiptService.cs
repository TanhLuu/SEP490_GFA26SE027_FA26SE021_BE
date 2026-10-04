using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
namespace BizConnect.BillingPayment.Application.Finance;
public sealed class ReceiptService(IFinancialStore store, IPaymentStore payments, IBillingActor actor, TimeProvider clock)
{
    public async Task<ReceiptView> IssueAsync(Guid invoiceId,Guid transactionId,CancellationToken ct)=>await store.InRequestAsync(transactionId,async()=>{
        await store.LockInvoiceAsync(invoiceId,ct);
        var invoice=await store.InvoiceAsync(invoiceId,ct)??throw new BillingException(404,"INVOICE_NOT_FOUND");
        PaymentRules.Access(actor.Identity,invoice,false);

        var payment=await store.TransactionAsync(transactionId,ct)??throw new BillingException(404,"TRANSACTION_NOT_FOUND");
        FinancialRules.Payment(invoice,payment);
        var intent=await payments.IntentAsync(payment.PaymentIntentId!.Value,ct);
        BillingActor.Require(intent?.InvoiceId==invoiceId,409,"PAYMENT_INVOICE_MISMATCH");
        BillingActor.Require(invoice.Status is BizConnect.BillingPayment.Domain.Enums.InvoiceStatus.PAID or BizConnect.BillingPayment.Domain.Enums.InvoiceStatus.PARTIALLY_PAID or BizConnect.BillingPayment.Domain.Enums.InvoiceStatus.REFUNDED,422,"RECEIPT_INVOICE_NOT_COLLECTED");
        var previous=await store.ReceiptByTransactionAsync(transactionId,ct);
        if(previous is not null)return FinancialRules.View(previous);
        var receipt=new Receipt{ReceiptId=Guid.NewGuid(),InvoiceId=invoiceId,PaymentTransactionId=transactionId,
            ReceiptNumber="RC-"+Guid.NewGuid().ToString("N"),IssuedAt=clock.GetUtcNow()};
        store.Add(receipt);await store.SaveAsync(ct);return FinancialRules.View(receipt);
    },ct);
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
