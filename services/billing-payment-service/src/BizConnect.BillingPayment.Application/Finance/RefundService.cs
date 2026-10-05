using BizConnect.BillingPayment.Domain.Policies;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
namespace BizConnect.BillingPayment.Application.Finance;
public sealed class RefundService(IFinancialStore store, IPaymentStore payments, IBillingActor actor,
    IMoMoRuntime runtime, IMoMoPaymentClient momo, TimeProvider clock)
{
    private DateTimeOffset Now=>InvoiceRules.Utc(clock.GetUtcNow());
    private async Task<Invoice> Invoice(Guid id,CancellationToken ct)=>await store.InvoiceAsync(id,ct)??throw new BillingException(404,"INVOICE_NOT_FOUND");
    private async Task<(PaymentTransaction,PaymentIntent)> Original(Refund r,Invoice invoice,CancellationToken ct){
        var transaction=await store.TransactionAsync(r.OriginalTransactionId,ct)??throw new BillingException(404,"TRANSACTION_NOT_FOUND");
        FinancialRules.Payment(invoice,transaction);
        var intent=await payments.IntentAsync(transaction.PaymentIntentId!.Value,ct)??throw new BillingException(404,"PAYMENT_INTENT_NOT_FOUND");
        BillingActor.Require(intent.InvoiceId==invoice.InvoiceId && intent.Currency=="VND" && transaction.ProviderTransactionId is not null &&
            long.TryParse(transaction.ProviderTransactionId,NumberStyles.None,CultureInfo.InvariantCulture,out var transId) && transId>0,
            409,"PAYMENT_INVOICE_MISMATCH");
        return(transaction,intent);
    }
    private async Task<MoMoDestination> Destination(PaymentIntent intent,CancellationToken ct){
        if(intent.TenantPaymentConfigurationId is null){
            var dest=await runtime.PlatformAsync(ct);
            BillingActor.Require(dest.PartnerCode==intent.DestinationReferenceSnapshot,422,"PAYMENT_DESTINATION_CHANGED");return dest;
        }
        var config=await payments.ConfigurationAsync(intent.TenantPaymentConfigurationId.Value,ct);
        BillingActor.Require(config?.DestinationReference==intent.DestinationReferenceSnapshot && !string.IsNullOrWhiteSpace(config?.SecretReference),
            422,"PAYMENT_DESTINATION_UNAVAILABLE");
        return await runtime.DestinationAsync(intent.DestinationReferenceSnapshot!,config!.SecretReference!,ct);
    }
    private void Event(Refund r,RefundStatus? from){
        var options=new JsonSerializerOptions(JsonSerializerDefaults.Web);options.Converters.Add(new JsonStringEnumConverter());
        store.Add(new OutboxMessage{EventId=Guid.NewGuid(),EventType="billing.refund.status_changed.v1",AggregateType="Refund",
            AggregateId=r.RefundId,PayloadVersion=1,OccurredAt=Now,Status=OutboxStatus.PENDING,
            Payload=JsonSerializer.Serialize(new{r.RefundId,r.InvoiceId,r.OriginalTransactionId,r.Amount,fromStatus=from,toStatus=r.Status,occurredAt=Now},options)});
    }
    private void Transition(Refund r,RefundStatus next){var from=r.Status;r.Status=next;Event(r,from);}
    public async Task<RefundView> RequestAsync(Guid invoiceId,Guid transactionId,RefundRequest request,CancellationToken ct){
        FinancialRules.Request(request);
        return await store.InRequestAsync(request.RefundId,async()=>{
            await store.LockInvoiceAsync(invoiceId,ct);
            var invoice=await Invoice(invoiceId,ct);FinancialRules.Admin(actor.Identity,invoice);
            var existing=await store.RefundAsync(request.RefundId,ct);
            if(existing is not null){
                BillingActor.Require(existing.InvoiceId==invoiceId && existing.OriginalTransactionId==transactionId &&
                    existing.Amount==request.Amount && existing.Reason==request.Reason,409,"REFUND_REQUEST_CONFLICT");
                return FinancialRules.View(existing);
            }
            var r=new Refund{RefundId=request.RefundId,InvoiceId=invoiceId,OriginalTransactionId=transactionId,
                RequestedByAccountId=actor.Identity!.AccountId,Amount=request.Amount,Reason=request.Reason,Status=RefundStatus.REQUESTED,RequestedAt=Now};
            var (payment,_)=await Original(r,invoice,ct);
            BillingActor.Require(invoice.Status is InvoiceStatus.PAID or InvoiceStatus.PARTIALLY_PAID,409,"INVOICE_NOT_REFUNDABLE");
            BillingActor.Require(request.Amount+await store.ReservedAsync(transactionId,null,ct)<=payment.Amount,409,"REFUND_AMOUNT_EXCEEDED");
            store.Add(r);Event(r,null);await store.SaveAsync(ct);return FinancialRules.View(r);
        },ct);
    }
    public async Task<RefundView> DecideAsync(Guid id,bool approve,CancellationToken ct)=>await store.InRequestAsync(id,async()=>{
        var r=await store.RefundAsync(id,ct)??throw new BillingException(404,"REFUND_NOT_FOUND");
        await store.LockInvoiceAsync(r.InvoiceId,ct);
        FinancialRules.Admin(actor.Identity,await Invoice(r.InvoiceId,ct));
        var target=approve?RefundStatus.APPROVED:RefundStatus.REJECTED;
        if(r.Status==target)return FinancialRules.View(r);
        BillingActor.Require(r.Status==RefundStatus.REQUESTED,409,"REFUND_TRANSITION_INVALID");
        Transition(r,target);await store.SaveAsync(ct);return FinancialRules.View(r);
    },ct);
    public async Task<RefundView> GetAsync(Guid id,CancellationToken ct){
        var r=await store.RefundAsync(id,ct)??throw new BillingException(404,"REFUND_NOT_FOUND");
        PaymentRules.Access(actor.Identity,await Invoice(r.InvoiceId,ct),false);return FinancialRules.View(r);
    }
    public async Task<IReadOnlyList<RefundView>> ListAsync(Guid invoiceId,CancellationToken ct){
        PaymentRules.Access(actor.Identity,await Invoice(invoiceId,ct),false);
        return (await store.RefundsAsync(invoiceId,ct)).Select(FinancialRules.View).ToArray();
    }
    public async Task<RefundView> ExecuteAsync(Guid id,bool recovery,CancellationToken ct){
        var prepared=await store.InRequestAsync(id,async()=>{
            var r=await store.RefundAsync(id,ct)??throw new BillingException(404,"REFUND_NOT_FOUND");
            await store.LockInvoiceAsync(r.InvoiceId,ct);
            var invoice=await Invoice(r.InvoiceId,ct);FinancialRules.Admin(actor.Identity,invoice);
            if(r.Status is RefundStatus.SUCCEEDED or RefundStatus.FAILED or RefundStatus.REJECTED)
                return(Refund:r,Destination:(MoMoDestination?)null,Order:(MoMoRefundOrder?)null);
            if(!recovery && r.Status==RefundStatus.PROCESSING)
                return(Refund:r,Destination:(MoMoDestination?)null,Order:(MoMoRefundOrder?)null);
            BillingActor.Require(r.Status==(recovery?RefundStatus.PROCESSING:RefundStatus.APPROVED),409,"REFUND_TRANSITION_INVALID");
            var(payment,intent)=await Original(r,invoice,ct);
            BillingActor.Require(r.Amount+await store.ReservedAsync(payment.PaymentTransactionId,r.RefundId,ct)<=payment.Amount,409,"REFUND_AMOUNT_EXCEEDED");
            var destination=await Destination(intent,ct);
            var order=new MoMoRefundOrder(id.ToString("N"),"BR-"+id.ToString("N"),
                long.Parse(payment.ProviderTransactionId!,CultureInfo.InvariantCulture),(long)r.Amount,r.Reason);
            if(!recovery){Transition(r,RefundStatus.PROCESSING);await store.SaveAsync(ct);}
            return(Refund:r,Destination:(MoMoDestination?)destination,Order:(MoMoRefundOrder?)order);
        },ct);
        if(prepared.Order is null)return FinancialRules.View(prepared.Refund);
        // Ambiguous HTTP outcomes deliberately retain PROCESSING and its reservation.
        // Recovery queries the persisted refund identity; it never launches a second refund.
        var result=recovery?await momo.QueryRefundAsync(prepared.Destination!,prepared.Order,ct):
            await momo.RefundAsync(prepared.Destination!,prepared.Order,ct);
        return await store.InRequestAsync(id,async()=>{
            var r=(await store.RefundAsync(id,ct))!;await store.LockInvoiceAsync(r.InvoiceId,ct);
            var invoice=await Invoice(r.InvoiceId,ct);var(payment,_)=await Original(r,invoice,ct);
            BillingActor.Require(result.PartnerCode==prepared.Destination!.PartnerCode && result.OrderId==prepared.Order.OrderId &&
                result.Amount==r.Amount,502,"MOMO_REFUND_RESULT_MISMATCH");
            if(r.Status!=RefundStatus.PROCESSING)return FinancialRules.View(r);
            if(result.ResultCode==0){
                BillingActor.Require(result.TransId>0,502,"MOMO_REFUND_RESULT_INVALID");
                var providerId=result.TransId.ToString(CultureInfo.InvariantCulture);
                await store.LockProviderAsync(providerId,ct);
                BillingActor.Require(await store.ProviderTransactionAsync(providerId,ct) is null,409,"REFUND_PROVIDER_REPLAY");
                BillingActor.Require(r.Amount+await store.ReservedAsync(payment.PaymentTransactionId,r.RefundId,ct)<=payment.Amount,409,"REFUND_AMOUNT_EXCEEDED");
                DateTimeOffset occurred;
                try{occurred=DateTimeOffset.FromUnixTimeMilliseconds(result.ResponseTime);}
                catch(ArgumentOutOfRangeException){throw new BillingException(502,"MOMO_REFUND_RESULT_INVALID");}
                BillingActor.Require(occurred>=r.RequestedAt.AddMinutes(-5) && occurred<=Now.AddMinutes(5),502,"MOMO_REFUND_RESULT_INVALID");
                var previousRefunds=await store.RefundedAsync(invoice.InvoiceId,ct);
                BillingActor.Require(previousRefunds+r.Amount<=invoice.PaidAmount,409,"REFUND_COLLECTION_INVARIANT_VIOLATION");
                store.Add(new PaymentTransaction{PaymentTransactionId=Guid.NewGuid(),PaymentIntentId=payment.PaymentIntentId,
                    PaymentChannelId=payment.PaymentChannelId,ProviderTransactionId=providerId,TransactionType=TransactionType.REFUND,
                    Amount=r.Amount,Currency=payment.Currency,Status=PaymentTransactionStatus.SUCCEEDED,
                    OccurredAt=InvoiceRules.Utc(occurred),VerifiedAt=Now,CreatedAt=Now});
                r.ProviderRefundId=providerId;r.CompletedAt=Now;Transition(r,RefundStatus.SUCCEEDED);
                if(previousRefunds+r.Amount==invoice.PaidAmount){
                    var history=new InvoiceStatusHistory{InvoiceStatusHistoryId=Guid.NewGuid(),InvoiceId=invoice.InvoiceId,FromStatus=invoice.Status,
                        ToStatus=InvoiceStatus.REFUNDED,ChangedByType=ActorType.PROVIDER,Reason="Verified full MOMO refund",ChangedAt=Now};
                    invoice.Status=InvoiceStatus.REFUNDED;invoice.UpdatedAt=Now;
                    // paid_amount and receipts preserve historical gross collection; refund history records returned money.
                    store.Add(history);store.Add(InvoiceEvents.Changed(invoice,history));
                }
            }else if(FinancialRules.RefundFailure(result.ResultCode)){r.CompletedAt=Now;Transition(r,RefundStatus.FAILED);}
            await store.SaveAsync(ct);return FinancialRules.View(r);
        },ct);
    }
}
