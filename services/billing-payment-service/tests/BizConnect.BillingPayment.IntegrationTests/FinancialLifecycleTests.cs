using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Invoices;
using BizConnect.BillingPayment.Infrastructure.Seeding;
using BizConnect.BillingPayment.Testing;
using Microsoft.EntityFrameworkCore;
using Xunit;
namespace BizConnect.BillingPayment.IntegrationTests;
[Collection("PostgreSQL")]
public sealed class FinancialLifecycleTests(PostgreSqlFixture fixture)
{
    private static readonly Guid Company=Guid.Parse("51050000-0000-0000-0000-000000006001");
    private static string TransactionRoute(Guid invoice,Guid transaction)=>"/api/billing/invoices/"+invoice+"/transactions/"+transaction;
    private static string RefundRoute(Guid id)=>"/api/billing/refunds/"+id;
    private static async Task<JsonElement> Expect(HttpResponseMessage response,HttpStatusCode status=HttpStatusCode.OK){
        var text=await response.Content.ReadAsStringAsync();Assert.True(response.StatusCode==status,$"Expected {status}: {response.StatusCode} {text}");
        Assert.DoesNotContain(MoMoFixture.Secret,text);Assert.DoesNotContain(MoMoFixture.Access,text);
        return text.Length==0?default:JsonSerializer.Deserialize<JsonElement>(text);
    }
    private static async Task<Invoice> Arrange(TestDatabase database){
        await using var db=database.OpenContext();await new DevelopmentDataSeeder(db).SeedAsync(true,true,default);
        var config=await db.TenantPaymentConfigurations.SingleAsync();config.Status=ActiveStatus.ACTIVE;config.IsDefault=true;
        config.DestinationReference="FIXTURE";config.SecretReference="secret://fixture/momo";await db.SaveChangesAsync();
        var actor=new BillingActor();var service=new BillingServiceActor();service.SetVerifiedIdentity(new("company-membership-service",null,["billing.membership-fee.create"]));
        var outcome=await new InvoiceService(new InvoiceStore(db),actor,service,TimeProvider.System).CreateMembershipAsync(new(){
            MembershipFeeObligationId=Guid.NewGuid(),TenantId=BillingApi.TenantA,CompanyId=Company,MembershipTierId=DevelopmentDataSeeder.TierId,
            DueAt=DateTimeOffset.UtcNow.AddDays(7)},default);
        return await db.Invoices.SingleAsync(x=>x.InvoiceId==outcome.Invoice.InvoiceId);
    }
    private static async Task<(Guid Intent,Guid Request,Guid Transaction)> Pay(TestDatabase database,PaymentApi api,Invoice invoice,bool settle=true){
        using var payer=api.Client();var request=Guid.NewGuid();
        var launch=await Expect(await payer.PostAsJsonAsync("/api/billing/invoices/"+invoice.InvoiceId+"/payment-intents",new{clientRequestId=request}));
        var intent=launch.GetProperty("intent").GetProperty("paymentIntentId").GetGuid();
        if(!settle)return(intent,request,Guid.Empty);
        using var anonymous=api.Client(null);
        await Expect(await anonymous.PostAsJsonAsync("/api/billing/momo/ipn",MoMoFixture.Ipn(invoice.InvoiceId,intent,request)),HttpStatusCode.NoContent);
        await using var db=database.OpenContext();return(intent,request,(await db.PaymentTransactions.SingleAsync()).PaymentTransactionId);
    }
    private static async Task Request(HttpClient admin,Guid invoice,Guid transaction,Guid refund,decimal amount=500000,string reason="Controlled refund"){
        await Expect(await admin.PostAsJsonAsync(TransactionRoute(invoice,transaction)+"/refunds",new{refundId=refund,amount,reason}));
    }
    private static async Task Approve(HttpClient admin,Guid refund)=>await Expect(await admin.PostAsync(RefundRoute(refund)+"/approve",null));

    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Receipt_IssuesOnceAcrossHostsValidatesPaymentAndPreservesHistory(){
        await using var database=await fixture.CreateDatabaseAsync();var invoice=await Arrange(database);
        using var transport=new MoMoFixture();await using var a=new PaymentApi(database,transport);await using var b=new PaymentApi(database,transport);
        var paid=await Pay(database,a,invoice);using var payer=a.Client();using var payer2=b.Client();
        var history=await Expect(await payer.GetAsync("/api/billing/invoices/"+invoice.InvoiceId+"/transactions"));
        Assert.Equal(paid.Transaction,history.GetProperty("items")[0].GetProperty("paymentTransactionId").GetGuid());
        Assert.False(history.GetProperty("items")[0].TryGetProperty("providerTransactionId",out _));
        using(var denied=a.Client("bo"))await Expect(await denied.GetAsync("/api/billing/invoices/"+invoice.InvoiceId+"/transactions"),HttpStatusCode.Forbidden);
        await Expect(await payer.GetAsync("/api/billing/invoices/"+invoice.InvoiceId+"/transactions?pageSize=101"),HttpStatusCode.BadRequest);
        var responses=await Task.WhenAll(Enumerable.Range(0,10).Select(i=>(i%2==0?payer:payer2).PostAsync(TransactionRoute(invoice.InvoiceId,paid.Transaction)+"/receipt",null)));
        var bodies=await Task.WhenAll(responses.Select(x=>Expect(x)));
        Assert.Single(bodies.Select(x=>x.GetProperty("receiptId").GetGuid()).Distinct());
        await using var db=database.OpenContext();var receipt=Assert.Single(await db.Receipts.ToArrayAsync());
        Assert.StartsWith("RC-",receipt.ReceiptNumber);Assert.Null(receipt.ObjectKey);
        await Expect(await payer.GetAsync("/api/billing/receipts/"+receipt.ReceiptId));
        await Expect(await payer.GetAsync("/api/billing/invoices/"+invoice.InvoiceId+"/receipts"));
        using var foreign=a.Client("bo");await Expect(await foreign.GetAsync("/api/billing/receipts/"+receipt.ReceiptId),HttpStatusCode.Forbidden);
        await Expect(await payer.PostAsync(TransactionRoute(Guid.NewGuid(),paid.Transaction)+"/receipt",null),HttpStatusCode.NotFound);
        db.PaymentTransactions.Single().Status=PaymentTransactionStatus.FAILED;await db.SaveChangesAsync();
        await Expect(await payer.PostAsync(TransactionRoute(invoice.InvoiceId,paid.Transaction)+"/receipt",null),HttpStatusCode.UnprocessableEntity);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Refund_PartialThenFullKeepsGrossCollectionReceiptAndAtomicEvents(){
        await using var database=await fixture.CreateDatabaseAsync();var invoice=await Arrange(database);
        using var transport=new MoMoFixture();await using var api=new PaymentApi(database,transport);var paid=await Pay(database,api,invoice);
        using var admin=api.Client("aa-a");using var payer=api.Client();
        await Expect(await payer.PostAsync(TransactionRoute(invoice.InvoiceId,paid.Transaction)+"/receipt",null));
        var first=Guid.NewGuid();await Request(admin,invoice.InvoiceId,paid.Transaction,first,200000);await Approve(admin,first);
        var partial=await Expect(await admin.PostAsync(RefundRoute(first)+"/execute",null));Assert.Equal("SUCCEEDED",partial.GetProperty("status").GetString());
        await using(var db=database.OpenContext()){var current=await db.Invoices.SingleAsync();Assert.Equal(InvoiceStatus.PAID,current.Status);Assert.Equal(500000,current.PaidAmount);}
        transport.RefundTransId++;var second=Guid.NewGuid();await Request(admin,invoice.InvoiceId,paid.Transaction,second,300000);await Approve(admin,second);
        await Expect(await admin.PostAsync(RefundRoute(second)+"/execute",null));
        await Expect(await admin.PostAsync(RefundRoute(second)+"/execute",null));
        await using var verify=database.OpenContext();var refunded=await verify.Invoices.SingleAsync();
        Assert.Equal(InvoiceStatus.REFUNDED,refunded.Status);Assert.Equal(500000,refunded.PaidAmount);Assert.NotNull(refunded.PaidAt);
        Assert.Single(await verify.Receipts.ToArrayAsync());Assert.Equal(2,await verify.PaymentTransactions.CountAsync(x=>x.TransactionType==TransactionType.REFUND));
        Assert.Single(await verify.InvoiceStatusHistories.Where(x=>x.ToStatus==InvoiceStatus.REFUNDED).ToArrayAsync());
        Assert.Equal(8,await verify.OutboxMessages.CountAsync(x=>x.EventType=="billing.refund.status_changed.v1"));
        Assert.Equal(2,await verify.OutboxMessages.CountAsync(x=>x.EventType==InvoiceEvents.StatusChanged));
        Assert.All(await verify.OutboxMessages.ToArrayAsync(),x=>Assert.Equal(OutboxStatus.PENDING,x.Status));
        Assert.Single(await verify.PaymentAllocations.ToArrayAsync());
        Assert.Equal("PAYMENT",(await verify.PaymentTransactions.SingleAsync(x=>x.PaymentTransactionId==paid.Transaction)).TransactionType.ToString());
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Refund_RequestIdempotencyReservationsAndAuthorizationAcrossHosts(){
        await using var database=await fixture.CreateDatabaseAsync();var invoice=await Arrange(database);
        using var transport=new MoMoFixture();await using var a=new PaymentApi(database,transport);await using var b=new PaymentApi(database,transport);
        var paid=await Pay(database,a,invoice);using var admin=a.Client("aa-a");using var admin2=b.Client("aa-a");var id=Guid.NewGuid();
        var responses=await Task.WhenAll(Enumerable.Range(0,10).Select(i=>(i%2==0?admin:admin2).PostAsJsonAsync(TransactionRoute(invoice.InvoiceId,paid.Transaction)+"/refunds",new{refundId=id,amount=300000,reason="Same"})));
        foreach(var response in responses)await Expect(response);
        await Expect(await admin.PostAsJsonAsync(TransactionRoute(invoice.InvoiceId,paid.Transaction)+"/refunds",new{refundId=id,amount=300001,reason="Same"}),HttpStatusCode.Conflict);
        var others=await Task.WhenAll(admin.PostAsJsonAsync(TransactionRoute(invoice.InvoiceId,paid.Transaction)+"/refunds",new{refundId=Guid.NewGuid(),amount=200000,reason="Reserve"}),
            admin2.PostAsJsonAsync(TransactionRoute(invoice.InvoiceId,paid.Transaction)+"/refunds",new{refundId=Guid.NewGuid(),amount=200000,reason="Reserve"}));
        Assert.Single(others,x=>x.StatusCode==HttpStatusCode.OK);Assert.Single(others,x=>x.StatusCode==HttpStatusCode.Conflict);
        foreach(var user in new[]{"payer","bo","aa-b","sa","custom"}){using var denied=a.Client(user);
            await Expect(await denied.PostAsJsonAsync(TransactionRoute(invoice.InvoiceId,paid.Transaction)+"/refunds",new{refundId=Guid.NewGuid(),amount=1000,reason="Denied"}),HttpStatusCode.Forbidden);}
        using var anonymous=a.Client(null);
        await Expect(await anonymous.PostAsJsonAsync(TransactionRoute(invoice.InvoiceId,paid.Transaction)+"/refunds",new{refundId=Guid.NewGuid(),amount=1000,reason="Denied"}),HttpStatusCode.Unauthorized);
        await using var db=database.OpenContext();Assert.Equal(2,await db.Refunds.CountAsync());Assert.Equal(500000,await db.Refunds.SumAsync(x=>x.Amount));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Refund_TimeoutRecoversSameProviderIdentityWithoutSecondExecute(){
        await using var database=await fixture.CreateDatabaseAsync();var invoice=await Arrange(database);
        using var transport=new MoMoFixture();await using var api=new PaymentApi(database,transport);var paid=await Pay(database,api,invoice);
        using var admin=api.Client("aa-a");var id=Guid.NewGuid();await Request(admin,invoice.InvoiceId,paid.Transaction,id);await Approve(admin,id);
        transport.Failure="timeout";var failure=await Expect(await admin.PostAsync(RefundRoute(id)+"/execute",null),HttpStatusCode.ServiceUnavailable);
        Assert.DoesNotContain("fixture-raw",failure.ToString());
        transport.Failure=null;await Expect(await admin.PostAsync(RefundRoute(id)+"/execute",null));
        Assert.Single(transport.Requests); // Only original payment Create; execute retry does not launch another refund.
        await Expect(await admin.PostAsync(RefundRoute(id)+"/refresh",null));
        await Expect(await admin.PostAsync(RefundRoute(id)+"/refresh",null));
        var query=Assert.Single(transport.Requests,x=>x.GetProperty("orderId").GetString()=="BR-"+id.ToString("N"));
        Assert.Equal("BR-"+id.ToString("N"),query.GetProperty("orderId").GetString());
        await using var db=database.OpenContext();Assert.Equal(RefundStatus.SUCCEEDED,(await db.Refunds.SingleAsync()).Status);
        Assert.Single(await db.PaymentTransactions.Where(x=>x.TransactionType==TransactionType.REFUND).ToArrayAsync());
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Refund_ExecuteRaceCallsProviderOnceRejectsInvalidCorrelationAndFinalFailure(){
        await using var database=await fixture.CreateDatabaseAsync();var invoice=await Arrange(database);
        using var transport=new MoMoFixture();await using var a=new PaymentApi(database,transport);await using var b=new PaymentApi(database,transport);
        var paid=await Pay(database,a,invoice);using var admin=a.Client("aa-a");using var other=b.Client("aa-a");
        var id=Guid.NewGuid();await Request(admin,invoice.InvoiceId,paid.Transaction,id);await Approve(admin,id);
        var started=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        transport.RefundBarrier=async()=>{started.TrySetResult();await release.Task.WaitAsync(TimeSpan.FromSeconds(20));};
        var execution=admin.PostAsync(RefundRoute(id)+"/execute",null);await started.Task.WaitAsync(TimeSpan.FromSeconds(20));
        await Expect(await other.PostAsync(RefundRoute(id)+"/execute",null));release.TrySetResult();await Expect(await execution);
        Assert.Equal(2,transport.Requests.Count);
        await using(var db=database.OpenContext()){Assert.Single(await db.PaymentTransactions.Where(x=>x.TransactionType==TransactionType.REFUND).ToArrayAsync());}
        // A separate paid invoice validates mismatched response and terminal refund failures without rewriting success.
        await using var second=await fixture.CreateDatabaseAsync();var next=await Arrange(second);
        using var provider=new MoMoFixture();await using var api=new PaymentApi(second,provider);var p=await Pay(second,api,next);
        using var aa=api.Client("aa-a");var bad=Guid.NewGuid();await Request(aa,next.InvoiceId,p.Transaction,bad);await Approve(aa,bad);
        provider.WrongAmount=true;await Expect(await aa.PostAsync(RefundRoute(bad)+"/execute",null),HttpStatusCode.BadGateway);
        provider.WrongAmount=false;provider.RefundResultCode=1081;
        await Expect(await aa.PostAsync(RefundRoute(bad)+"/refresh",null));
        await using var check=second.OpenContext();Assert.Equal(RefundStatus.FAILED,(await check.Refunds.SingleAsync()).Status);
        Assert.Equal(0,await check.PaymentTransactions.CountAsync(x=>x.TransactionType==TransactionType.REFUND));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Refund_RejectAndInvalidRequestsDoNotCallProvider(){
        await using var database=await fixture.CreateDatabaseAsync();var invoice=await Arrange(database);
        using var transport=new MoMoFixture();await using var api=new PaymentApi(database,transport);var paid=await Pay(database,api,invoice);
        using var aa=api.Client("aa-a");
        foreach(var amount in new[]{0m,-1m,999m,1000.1m})
            await Expect(await aa.PostAsJsonAsync(TransactionRoute(invoice.InvoiceId,paid.Transaction)+"/refunds",new{refundId=Guid.NewGuid(),amount,reason="Invalid"}),HttpStatusCode.BadRequest);
        await Expect(await aa.PostAsJsonAsync(TransactionRoute(invoice.InvoiceId,paid.Transaction)+"/refunds",new{refundId=Guid.NewGuid(),amount=500001,reason="Too much"}),HttpStatusCode.Conflict);
        var id=Guid.NewGuid();await Request(aa,invoice.InvoiceId,paid.Transaction,id);
        await Expect(await aa.PostAsync(RefundRoute(id)+"/execute",null),HttpStatusCode.Conflict);
        await Expect(await aa.PostAsync(RefundRoute(id)+"/reject",null));await Expect(await aa.PostAsync(RefundRoute(id)+"/reject",null));
        await Expect(await aa.PostAsync(RefundRoute(id)+"/approve",null),HttpStatusCode.Conflict);
        var newId=Guid.NewGuid();await Request(aa,invoice.InvoiceId,paid.Transaction,newId);
        await using(var db=database.OpenContext()){(await db.PaymentTransactions.SingleAsync()).Status=PaymentTransactionStatus.FAILED;await db.SaveChangesAsync();}
        await Expect(await aa.PostAsJsonAsync(TransactionRoute(invoice.InvoiceId,paid.Transaction)+"/refunds",new{refundId=Guid.NewGuid(),amount=1000,reason="Failed original"}),HttpStatusCode.UnprocessableEntity);
        Assert.Single(transport.Requests);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Reconciliation_CleanBatchConcurrentRetryClosesWithoutFinancialMutation(){
        await using var database=await fixture.CreateDatabaseAsync();var invoice=await Arrange(database);
        using var transport=new MoMoFixture();await using var a=new PaymentApi(database,transport);await using var b=new PaymentApi(database,transport);
        await Pay(database,a,invoice);using var sa=a.Client("sa");using var second=b.Client("sa");
        var id=Guid.NewGuid();var request=new{batchId=id,periodStart=DateTimeOffset.UtcNow.AddHours(-1),periodEnd=DateTimeOffset.UtcNow.AddHours(1)};
        var responses=await Task.WhenAll(sa.PostAsJsonAsync("/api/billing/reconciliations",request),second.PostAsJsonAsync("/api/billing/reconciliations",request));
        foreach(var response in responses){var body=await Expect(response);Assert.Equal("MATCHED",body.GetProperty("status").GetString());Assert.Equal(1,body.GetProperty("items").GetArrayLength());}
        await Expect(await sa.PostAsync("/api/billing/reconciliations/"+id+"/close",null));
        await Expect(await sa.PostAsync("/api/billing/reconciliations/"+id+"/run",null));
        await using var db=database.OpenContext();Assert.Single(await db.ReconciliationItems.ToArrayAsync());Assert.Single(await db.PaymentTransactions.ToArrayAsync());
        Assert.Single(await db.PaymentAllocations.ToArrayAsync());Assert.Equal(ReconciliationStatus.CLOSED,(await db.Set<ReconciliationBatch>().SingleAsync()).Status);
        Assert.NotNull((await db.Set<ReconciliationBatch>().SingleAsync()).ClosedAt);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Reconciliation_MismatchMissingSidesStayNeedReviewWithoutBlindRepair(){
        foreach(var scenario in new[]{"amount","missing-provider","missing-system"}){
            await using var database=await fixture.CreateDatabaseAsync();var invoice=await Arrange(database);
            using var transport=new MoMoFixture();await using var api=new PaymentApi(database,transport);
            await Pay(database,api,invoice,scenario!="missing-system");using var sa=api.Client("sa");
            transport.WrongAmount=scenario=="amount";transport.QueryResultCode=scenario=="missing-provider"?42:0;
            var result=await Expect(await sa.PostAsJsonAsync("/api/billing/reconciliations",new{batchId=Guid.NewGuid(),periodStart=DateTimeOffset.UtcNow.AddHours(-1),periodEnd=DateTimeOffset.UtcNow.AddHours(1)}));
            Assert.Equal("NEED_REVIEW",result.GetProperty("status").GetString());
            var match=scenario=="amount"?"AMOUNT_MISMATCH":scenario=="missing-provider"?"MISSING_PROVIDER":"MISSING_SYSTEM";
            Assert.Equal(match,result.GetProperty("items")[0].GetProperty("matchStatus").GetString());
            var id=result.GetProperty("batchId").GetGuid();
            await Expect(await sa.PostAsync("/api/billing/reconciliations/"+id+"/close",null),HttpStatusCode.Conflict);
            await using var db=database.OpenContext();Assert.Equal(scenario=="missing-system"?0:500000,(await db.Invoices.SingleAsync()).PaidAmount);
            Assert.Equal(scenario=="missing-system"?0:1,await db.PaymentTransactions.CountAsync());
        }
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Reconciliation_InvalidUnresolvedAndUnauthorizedRequestsFailSafely(){
        await using var database=await fixture.CreateDatabaseAsync();var invoice=await Arrange(database);
        using var transport=new MoMoFixture();await using var api=new PaymentApi(database,transport);await Pay(database,api,invoice,false);
        using var sa=api.Client("sa");var now=DateTimeOffset.UtcNow;
        await Expect(await sa.PostAsJsonAsync("/api/billing/reconciliations",new{batchId=Guid.NewGuid(),periodStart=now,periodEnd=now}),HttpStatusCode.BadRequest);
        await Expect(await sa.PostAsJsonAsync("/api/billing/reconciliations",new{batchId=Guid.NewGuid(),periodStart=now.AddHours(-1),periodEnd=now,provider="VNPAY"}),HttpStatusCode.BadRequest);
        foreach(var user in new[]{"payer","aa-a","aa-b","custom"}){using var denied=api.Client(user);
            await Expect(await denied.PostAsJsonAsync("/api/billing/reconciliations",new{batchId=Guid.NewGuid(),periodStart=now.AddHours(-1),periodEnd=now.AddHours(1)}),HttpStatusCode.Forbidden);}
        transport.QueryResultCode=7000;var id=Guid.NewGuid();
        await Expect(await sa.PostAsJsonAsync("/api/billing/reconciliations",new{batchId=id,periodStart=now.AddHours(-1),periodEnd=now.AddHours(1)}),HttpStatusCode.UnprocessableEntity);
        await using(var db=database.OpenContext()){Assert.Equal(ReconciliationStatus.OPEN,(await db.Set<ReconciliationBatch>().SingleAsync()).Status);Assert.Empty(await db.ReconciliationItems.ToArrayAsync());}
        transport.QueryResultCode=0;await Expect(await sa.PostAsync("/api/billing/reconciliations/"+id+"/run",null));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Refund_RecoveryCommitFailureRollsBackMoneyHistoryAndOutbox(){
        await using var database=await fixture.CreateDatabaseAsync();var invoice=await Arrange(database);
        using var transport=new MoMoFixture();await using var api=new PaymentApi(database,transport);var paid=await Pay(database,api,invoice);
        using var aa=api.Client("aa-a");var id=Guid.NewGuid();await Request(aa,invoice.InvoiceId,paid.Transaction,id);await Approve(aa,id);
        transport.Failure="timeout";await Expect(await aa.PostAsync(RefundRoute(id)+"/execute",null),HttpStatusCode.ServiceUnavailable);transport.Failure=null;
        var config=new Microsoft.Extensions.Configuration.ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{
            ["MoMo:RedirectUrl"]="https://example.invalid/return",["MoMo:IpnUrl"]="https://example.invalid/ipn"}).Build();
        var runtime=new BizConnect.BillingPayment.Infrastructure.Payments.MoMoRuntime(config,new BizConnect.BillingPayment.Infrastructure.Configuration.MoMoConfigurationSource(config));
        await using(var db=new BizConnect.BillingPayment.Infrastructure.Persistence.BillingPaymentDbContext(
            new DbContextOptionsBuilder<BizConnect.BillingPayment.Infrastructure.Persistence.BillingPaymentDbContext>()
                .UseNpgsql(database.ConnectionString).AddInterceptors(new FailRefundCommit()).Options)){
            var actor=new BillingActor();actor.SetVerifiedIdentity(new(Guid.NewGuid(),"ASSOCIATION_ADMIN","SYSTEM","TENANT",BillingApi.TenantA));
            var service=new RefundService(new BizConnect.BillingPayment.Infrastructure.Finance.FinancialStore(db),
                new BizConnect.BillingPayment.Infrastructure.Payments.PaymentStore(db),actor,runtime,
                new BizConnect.BillingPayment.Infrastructure.Payments.MoMoPaymentClient(new HttpClient(transport,false),transport),TimeProvider.System);
            await Assert.ThrowsAsync<InvalidOperationException>(()=>service.ExecuteAsync(id,true,default));
        }
        await using(var verify=database.OpenContext()){
            Assert.Equal(RefundStatus.PROCESSING,(await verify.Refunds.SingleAsync()).Status);
            Assert.Equal(InvoiceStatus.PAID,(await verify.Invoices.SingleAsync()).Status);
            Assert.Equal(0,await verify.PaymentTransactions.CountAsync(x=>x.TransactionType==TransactionType.REFUND));
            Assert.Equal(3,await verify.OutboxMessages.CountAsync(x=>x.EventType=="billing.refund.status_changed.v1"));
        }
        await Expect(await aa.PostAsync(RefundRoute(id)+"/refresh",null));
        await using var final=database.OpenContext();Assert.Equal(InvoiceStatus.REFUNDED,(await final.Invoices.SingleAsync()).Status);
        Assert.Single(await final.PaymentTransactions.Where(x=>x.TransactionType==TransactionType.REFUND).ToArrayAsync());
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task ReceiptAndRefund_RejectPendingAndForeignInvoiceCorrelation(){
        await using var database=await fixture.CreateDatabaseAsync();var invoice=await Arrange(database);
        using var transport=new MoMoFixture();await using var api=new PaymentApi(database,transport);var pending=await Pay(database,api,invoice,false);
        Guid transaction;
        await using(var db=database.OpenContext()){
            transaction=Guid.NewGuid();db.PaymentTransactions.Add(new PaymentTransaction{PaymentTransactionId=transaction,
                PaymentIntentId=pending.Intent,PaymentChannelId=DevelopmentDataSeeder.ChannelId,Amount=500000,Currency="VND",
                TransactionType=TransactionType.PAYMENT,Status=PaymentTransactionStatus.PENDING,CreatedAt=DateTimeOffset.UtcNow});
            await db.SaveChangesAsync();
        }
        using var payer=api.Client();using var aa=api.Client("aa-a");
        await Expect(await payer.PostAsync(TransactionRoute(invoice.InvoiceId,transaction)+"/receipt",null),HttpStatusCode.UnprocessableEntity);
        await Expect(await aa.PostAsJsonAsync(TransactionRoute(invoice.InvoiceId,transaction)+"/refunds",new{refundId=Guid.NewGuid(),amount=1000,reason="Pending"}),HttpStatusCode.UnprocessableEntity);
        await using(var db=database.OpenContext()){db.PaymentTransactions.Remove(await db.PaymentTransactions.SingleAsync());await db.SaveChangesAsync();}
        using var provider=api.Client(null);await Expect(await provider.PostAsJsonAsync("/api/billing/momo/ipn",
            MoMoFixture.Ipn(invoice.InvoiceId,pending.Intent,pending.Request)),HttpStatusCode.NoContent);
        await using(var db=database.OpenContext())transaction=(await db.PaymentTransactions.SingleAsync()).PaymentTransactionId;
        var foreign=await Arrange(database);
        await Expect(await payer.PostAsync(TransactionRoute(foreign.InvoiceId,transaction)+"/receipt",null),HttpStatusCode.Conflict);
        await Expect(await aa.PostAsJsonAsync(TransactionRoute(foreign.InvoiceId,transaction)+"/refunds",new{refundId=Guid.NewGuid(),amount=1000,reason="Foreign invoice"}),HttpStatusCode.Conflict);
        await using var check=database.OpenContext();Assert.Empty(await check.Receipts.ToArrayAsync());Assert.Empty(await check.Refunds.ToArrayAsync());
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Phase5SwaggerAndRuntimeAuth_AreProtectedWithoutBypass(){
        await using var database=await fixture.CreateDatabaseAsync();await Arrange(database);
        await using var api=new BillingApi(database,controlledIdentity:false,environment:"Development");using var anonymous=api.Client(null);
        var spec=await Expect(await anonymous.GetAsync("/swagger/v1/swagger.json"));
        foreach(var path in new[]{"/api/billing/refunds/{id}/execute","/api/billing/reconciliations","/api/billing/receipts/{id}"}){
            Assert.True(spec.GetProperty("paths").TryGetProperty(path,out var route));
            Assert.All(route.EnumerateObject(),op=>Assert.True(op.Value.GetProperty("security").GetArrayLength()>0));
        }
        foreach(var path in new[]{"/api/billing/refunds/"+Guid.NewGuid(),"/api/billing/receipts/"+Guid.NewGuid(),"/api/billing/reconciliations/"+Guid.NewGuid()}){
            await Expect(await anonymous.GetAsync(path),HttpStatusCode.Unauthorized);
            using var unconfigured=api.Client("opaque-runtime-probe");await Expect(await unconfigured.GetAsync(path),HttpStatusCode.ServiceUnavailable);
        }
    }
    private sealed class FailRefundCommit:Microsoft.EntityFrameworkCore.Diagnostics.SaveChangesInterceptor {
        public override ValueTask<int> SavedChangesAsync(Microsoft.EntityFrameworkCore.Diagnostics.SaveChangesCompletedEventData data,int result,CancellationToken ct=default)=>
            throw new InvalidOperationException("Controlled refund transaction rollback");
    }

}
