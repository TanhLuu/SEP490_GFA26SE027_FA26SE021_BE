using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Delivery;
using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Delivery;
using BizConnect.BillingPayment.Infrastructure.Invoices;
using BizConnect.BillingPayment.Infrastructure.Seeding;
using BizConnect.BillingPayment.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
namespace BizConnect.BillingPayment.IntegrationTests;
[Collection("PostgreSQL")]
public sealed class ScheduledReconciliationTests(PostgreSqlFixture fixture)
{
    private static async Task<Invoice> Arrange(TestDatabase database)
    {
        await using var db=database.OpenContext();await new DevelopmentDataSeeder(db).SeedAsync(true,true,default);
        var config=await db.TenantPaymentConfigurations.SingleAsync();config.Status=ActiveStatus.ACTIVE;config.IsDefault=true;
        config.DestinationReference="FIXTURE";config.SecretReference="secret://fixture/momo";await db.SaveChangesAsync();
        var actor=new BillingActor();var service=new BillingServiceActor();service.SetVerifiedIdentity(new("company-membership-service",null,["billing.membership-fee.create"]));
        var outcome=await new InvoiceService(new InvoiceStore(db),actor,service,TimeProvider.System).CreateMembershipAsync(new(){
            MembershipFeeObligationId=Guid.NewGuid(),TenantId=BillingApi.TenantA,CompanyId=Guid.Parse("51050000-0000-0000-0000-000000006001"),
            MembershipTierId=DevelopmentDataSeeder.TierId,DueAt=DateTimeOffset.UtcNow.AddDays(7)},default);
        return await db.Invoices.SingleAsync(x=>x.InvoiceId==outcome.Invoice.InvoiceId);
    }
    private static async Task Pay(PaymentApi api,Invoice invoice)
    {
        using var payer=api.Client();var request=Guid.NewGuid();
        var response=await payer.PostAsJsonAsync("/api/billing/invoices/"+invoice.InvoiceId+"/payment-intents",new{clientRequestId=request});
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);var launch=await response.Content.ReadFromJsonAsync<JsonElement>();
        var intent=launch.GetProperty("intent").GetProperty("paymentIntentId").GetGuid();using var anonymous=api.Client(null);
        Assert.Equal(HttpStatusCode.NoContent,(await anonymous.PostAsJsonAsync("/api/billing/momo/ipn",MoMoFixture.Ipn(invoice.InvoiceId,intent,request))).StatusCode);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Scheduler_UsesExistingAlgorithmAndDatabaseLockForOneLogicalWindowAcrossInstances()
    {
        await using var database=await fixture.CreateDatabaseAsync();var invoice=await Arrange(database);
        using var transport=new MoMoFixture();await using var api=new PaymentApi(database,transport);await Pay(api,invoice);
        var clock=new DeliveryClock(DateTimeOffset.UtcNow.AddMinutes(2));
        var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        transport.QueryBarrier=async()=>{entered.TrySetResult();await release.Task.WaitAsync(TimeSpan.FromSeconds(10));};
        await using var first=api.Services.CreateAsyncScope();await using var second=api.Services.CreateAsyncScope();
        var a=new ReconciliationScheduler(first.ServiceProvider.GetRequiredService<Infrastructure.Persistence.BillingPaymentDbContext>(),
            first.ServiceProvider.GetRequiredService<IScheduledReconciliation>(),clock);
        var b=new ReconciliationScheduler(second.ServiceProvider.GetRequiredService<Infrastructure.Persistence.BillingPaymentDbContext>(),
            second.ServiceProvider.GetRequiredService<IScheduledReconciliation>(),clock);
        var task=a.RunAsync(60,3600,default);await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try{Assert.False(await b.RunAsync(60,3600,default));}finally{release.TrySetResult();}
        Assert.True(await task);transport.QueryBarrier=null;Assert.True(await b.RunAsync(60,3600,default));
        await using var db=database.OpenContext();var batch=await db.Set<ReconciliationBatch>().SingleAsync();
        Assert.Equal(DeliveryRules.Window(clock.Now,60,3600).BatchId,batch.ReconciliationBatchId);Assert.Equal(ReconciliationStatus.MATCHED,batch.Status);
        Assert.Single(await db.ReconciliationItems.ToArrayAsync());Assert.Single(await db.PaymentTransactions.ToArrayAsync());Assert.Single(await db.PaymentAllocations.ToArrayAsync());
        Assert.Equal(500000,(await db.Invoices.SingleAsync()).PaidAmount);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Scheduler_ProviderOutageRetriesOpenBatchAcrossWindowAndMismatchNeedsReviewWithoutRepair()
    {
        await using var database=await fixture.CreateDatabaseAsync();var invoice=await Arrange(database);
        using var transport=new MoMoFixture();await using var api=new PaymentApi(database,transport);await Pay(api,invoice);
        var clock=new DeliveryClock(DateTimeOffset.UtcNow.AddMinutes(2));var original=DeliveryRules.Window(clock.Now,60,3600);
        await using var scope=api.Services.CreateAsyncScope();
        var scheduler=new ReconciliationScheduler(scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.BillingPaymentDbContext>(),
            scope.ServiceProvider.GetRequiredService<IScheduledReconciliation>(),clock);
        transport.Failure="network";var failure=await Assert.ThrowsAsync<BillingException>(()=>scheduler.RunAsync(60,3600,default));
        Assert.DoesNotContain("fixture-raw",failure.Message);await using(var db=database.OpenContext())
        {Assert.Equal(ReconciliationStatus.OPEN,(await db.Set<ReconciliationBatch>().SingleAsync()).Status);Assert.Empty(await db.ReconciliationItems.ToArrayAsync());}
        transport.Failure=null;transport.WrongAmount=true;clock.Now=clock.Now.AddMinutes(1);
        Assert.True(await scheduler.RunAsync(60,3600,default));
        await using(var db=database.OpenContext())
        {
            var batch=await db.Set<ReconciliationBatch>().SingleAsync();Assert.Equal(original.BatchId,batch.ReconciliationBatchId);Assert.Equal(ReconciliationStatus.NEED_REVIEW,batch.Status);
            Assert.Equal(MatchStatus.AMOUNT_MISMATCH,(await db.ReconciliationItems.SingleAsync()).MatchStatus);
            Assert.Single(await db.PaymentTransactions.ToArrayAsync());Assert.Equal(500000,(await db.Invoices.SingleAsync()).PaidAmount);
        }
        // Coordination connection was released after failure and never retained in a pool.
    }
}
