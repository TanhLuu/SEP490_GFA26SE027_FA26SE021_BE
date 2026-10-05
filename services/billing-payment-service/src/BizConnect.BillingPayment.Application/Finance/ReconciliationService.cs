using BizConnect.BillingPayment.Application.Delivery;
using BizConnect.BillingPayment.Domain.Policies;
using System.Security.Cryptography;
using System.Text;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
namespace BizConnect.BillingPayment.Application.Finance;
// Query-only diagnostics: no bulk settlement API, no blind financial repair; the internal scheduler reuses this same algorithm.
public sealed class ReconciliationService(IFinancialStore store,IPaymentStore payments,IBillingActor actor,
    IMoMoRuntime runtime,IMoMoPaymentClient momo,TimeProvider clock) : IScheduledReconciliation
{
    public async Task<ReconciliationView> StartAsync(ReconciliationRequest request,CancellationToken ct) {
        FinancialRules.Reconcile(actor.Identity); return await StartCoreAsync(request,ct);
    }
    // Internal application port for the configured worker. No HTTP route or manufactured user identity.
    async Task IScheduledReconciliation.RunScheduledAsync(ReconciliationWindow window,CancellationToken ct) {
        await StartCoreAsync(new(window.BatchId,window.Start,window.End),ct);
    }
    private async Task<ReconciliationView> StartCoreAsync(ReconciliationRequest request,CancellationToken ct){
        request=request with {PeriodStart=InvoiceRules.Utc(request.PeriodStart),PeriodEnd=InvoiceRules.Utc(request.PeriodEnd)};
        BillingActor.Require(request.BatchId!=Guid.Empty && request.PeriodStart<request.PeriodEnd &&
            request.PeriodEnd-request.PeriodStart<=TimeSpan.FromDays(31),400,"INVALID_RECONCILIATION_PERIOD");
        await store.InRequestAsync(request.BatchId,async()=>{
            var previous=await store.BatchAsync(request.BatchId,ct);
            if(previous is not null){BillingActor.Require(previous.PeriodStart==request.PeriodStart && previous.PeriodEnd==request.PeriodEnd,409,"RECONCILIATION_REQUEST_CONFLICT");return true;}
            store.Add(new ReconciliationBatch{ReconciliationBatchId=request.BatchId,ProviderCode=PaymentProvider.MOMO,
                PeriodStart=request.PeriodStart.ToUniversalTime(),PeriodEnd=request.PeriodEnd.ToUniversalTime(),Status=ReconciliationStatus.OPEN,CreatedAt=clock.GetUtcNow()});
            await store.SaveAsync(ct);return true;
        },ct);
        return await RunCoreAsync(request.BatchId,ct);
    }
    public async Task<ReconciliationView> RunAsync(Guid id,CancellationToken ct) {
        FinancialRules.Reconcile(actor.Identity); return await RunCoreAsync(id,ct);
    }
    private async Task<ReconciliationView> RunCoreAsync(Guid id,CancellationToken ct){
        var batch=await store.BatchAsync(id,ct)??throw new BillingException(404,"RECONCILIATION_NOT_FOUND");
        if(batch.Status!=ReconciliationStatus.OPEN)return await GetCoreAsync(id,ct);
        var intents=await store.IntentsAsync(batch.PeriodStart,batch.PeriodEnd,ct);
        BillingActor.Require(intents.Count<=500,422,"RECONCILIATION_BATCH_TOO_LARGE");
        foreach(var intent in intents){
            // Deterministic item identity plus DB batch lock prevents duplicates across hosts.
            var itemId=new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(id.ToString("N")+intent.PaymentIntentId.ToString("N"))).AsSpan(0,16));
            if((await store.ItemsAsync(id,ct)).Any(x=>x.ReconciliationItemId==itemId))continue;
            MoMoDestination destination;
            if(intent.TenantPaymentConfigurationId is null)destination=await runtime.PlatformAsync(ct);
            else{
                var config=await payments.ConfigurationAsync(intent.TenantPaymentConfigurationId.Value,ct);
                BillingActor.Require(config?.DestinationReference==intent.DestinationReferenceSnapshot && !string.IsNullOrWhiteSpace(config?.SecretReference),422,"PAYMENT_DESTINATION_UNAVAILABLE");
                destination=await runtime.DestinationAsync(intent.DestinationReferenceSnapshot!,config!.SecretReference!,ct);
            }
            BillingActor.Require(destination.PartnerCode==intent.DestinationReferenceSnapshot,422,"PAYMENT_DESTINATION_CHANGED");
            var result=await momo.QueryAsync(destination,new MoMoOrder(intent.ClientRequestId.ToString("N"),intent.ProviderReference!,
                (long)intent.RequestedAmount,"Billing invoice "+intent.InvoiceId.ToString("N")),ct,allowAmountMismatch:true);
            BillingActor.Require(PaymentRules.Succeeded(result.ResultCode)||PaymentRules.FinalFailure(result.ResultCode)||result.ResultCode==42,
                422,"RECONCILIATION_PROVIDER_STATE_UNRESOLVED");
            await store.InRequestAsync(id,async()=>{
                var current=(await store.BatchAsync(id,ct))!;await store.LockInvoiceAsync(intent.InvoiceId,ct);
                if(current.Status!=ReconciliationStatus.OPEN || (await store.ItemsAsync(id,ct)).Any(x=>x.ReconciliationItemId==itemId))return true;
                var local=await store.PaymentAsync(intent.PaymentIntentId,ct);
                var success=PaymentRules.Succeeded(result.ResultCode);
                BillingActor.Require(!success || result.TransId>0,502,"MOMO_RESULT_MISMATCH");
                var match=FinancialRules.Match(success,result.TransId,result.Amount,local);
                store.Add(new ReconciliationItem{ReconciliationItemId=itemId,ReconciliationBatchId=id,
                    PaymentTransactionId=local?.PaymentTransactionId,ProviderTransactionId=result.TransId>0?result.TransId.ToString(System.Globalization.CultureInfo.InvariantCulture):intent.ProviderReference!,
                    ProviderAmount=result.Amount,SystemAmount=local?.Amount,MatchStatus=match,
                    Note=match==MatchStatus.MATCHED?null:"Verified provider/local inconsistency; no automatic repair"});
                await store.SaveAsync(ct);return true;
            },ct);
        }
        await store.InRequestAsync(id,async()=>{
            var current=(await store.BatchAsync(id,ct))!;
            if(current.Status==ReconciliationStatus.OPEN){
                var items=await store.ItemsAsync(id,ct);
                current.Status=items.All(x=>x.MatchStatus==MatchStatus.MATCHED)?ReconciliationStatus.MATCHED:ReconciliationStatus.NEED_REVIEW;
                await store.SaveAsync(ct);
            }return true;
        },ct);
        return await GetCoreAsync(id,ct);
    }
    public async Task<ReconciliationView> GetAsync(Guid id,CancellationToken ct) {
        FinancialRules.Reconcile(actor.Identity); return await GetCoreAsync(id,ct);
    }
    private async Task<ReconciliationView> GetCoreAsync(Guid id,CancellationToken ct){
        var b=await store.BatchAsync(id,ct)??throw new BillingException(404,"RECONCILIATION_NOT_FOUND");
        return new(id,b.ProviderCode,b.PeriodStart,b.PeriodEnd,b.Status,b.ClosedAt,(await store.ItemsAsync(id,ct))
            .Select(x=>new ReconciliationItemView(x.ReconciliationItemId,x.PaymentTransactionId,x.ProviderTransactionId,x.ProviderAmount,x.SystemAmount,x.MatchStatus,x.Note)).ToArray());
    }
    public async Task<ReconciliationView> CloseAsync(Guid id,CancellationToken ct){
        FinancialRules.Reconcile(actor.Identity);
        await store.InRequestAsync(id,async()=>{
            var b=await store.BatchAsync(id,ct)??throw new BillingException(404,"RECONCILIATION_NOT_FOUND");
            if(b.Status==ReconciliationStatus.CLOSED)return true;
            BillingActor.Require(b.Status==ReconciliationStatus.MATCHED,409,"RECONCILIATION_UNRESOLVED");
            b.Status=ReconciliationStatus.CLOSED;b.ClosedAt=clock.GetUtcNow();await store.SaveAsync(ct);return true;
        },ct);return await GetCoreAsync(id,ct);
    }
}
