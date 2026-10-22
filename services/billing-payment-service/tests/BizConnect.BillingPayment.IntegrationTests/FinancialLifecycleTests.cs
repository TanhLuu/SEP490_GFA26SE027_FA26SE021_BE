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
using BizConnect.BillingPayment.IntegrationTests.Fixtures;
using BizConnect.BillingPayment.Testing;
using Microsoft.EntityFrameworkCore;
using Xunit;
namespace BizConnect.BillingPayment.IntegrationTests;
[Collection("PostgreSQL")]
public sealed class FinancialLifecycleTests(PostgreSqlFixture fixture)
{
    private static readonly Guid Company=Guid.Parse("51050000-0000-0000-0000-000000006001");
    private static string TransactionRoute(Guid invoice,Guid transaction)=>"/api/billing/invoices/"+invoice+"/transactions/"+transaction;
    private static async Task<JsonElement> Expect(HttpResponseMessage response,HttpStatusCode status=HttpStatusCode.OK){
        var text=await response.Content.ReadAsStringAsync();Assert.True(response.StatusCode==status,$"Expected {status}: {response.StatusCode} {text}");
        Assert.DoesNotContain(PayOsFixture.Checksum,text);Assert.DoesNotContain(PayOsFixture.ApiKey,text);
        return text.Length==0?default:JsonSerializer.Deserialize<JsonElement>(text);
    }
    private static async Task<Invoice> Arrange(TestDatabase database){
        await using var db=database.OpenContext();await new BillingTestData(db).SeedAsync(true,true,default);
        var config=await db.TenantPaymentConfigurations.SingleAsync();config.Status=ActiveStatus.ACTIVE;config.IsDefault=true;
        config.DestinationReference=PayOsFixture.Client;config.SecretReference="secret://fixture/payos";await db.SaveChangesAsync();
        var actor=new BillingActor();var service=new BillingServiceActor();service.SetVerifiedIdentity(new("company-membership-service",null,["billing.membership-fee.create"]));
        var outcome=await new InvoiceService(new InvoiceStore(db),actor,service,TimeProvider.System).CreateMembershipAsync(new(){
            MembershipFeeObligationId=Guid.NewGuid(),TenantId=BillingApi.TenantA,CompanyId=Company,MembershipPackageId=BillingTestData.PackageId,
            DueAt=DateTimeOffset.UtcNow.AddDays(7)},default);
        return await db.Invoices.SingleAsync(x=>x.InvoiceId==outcome.Invoice.InvoiceId);
    }
    private static async Task<(Guid Intent,Guid Request,Guid Transaction)> Pay(TestDatabase database,PaymentApi api,Invoice invoice,bool settle=true){
        using var payer=api.Client();var request=Guid.NewGuid();
        var launch=await Expect(await payer.PostAsJsonAsync("/api/billing/invoices/"+invoice.InvoiceId+"/payment-intents",new{clientRequestId=request}));
        var intent=launch.GetProperty("intent").GetProperty("paymentIntentId").GetGuid();
        if(!settle)return(intent,request,Guid.Empty);
        using var anonymous=api.Client(null);
        await Expect(await anonymous.PostAsJsonAsync("/api/billing/payos/webhook",PayOsFixture.Webhook(await OrderOf(database,intent))));
        await using var db=database.OpenContext();return(intent,request,(await db.PaymentTransactions.SingleAsync()).PaymentTransactionId);
    }
    private static async Task<long> OrderOf(TestDatabase database,Guid intent){
        await using var db=database.OpenContext();
        return long.Parse((await db.PaymentIntents.SingleAsync(x=>x.PaymentIntentId==intent)).ProviderReference!,System.Globalization.CultureInfo.InvariantCulture);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Receipt_AutomaticallyIssuedOnceAndReadableAcrossHosts(){
        await using var database=await fixture.CreateDatabaseAsync();var invoice=await Arrange(database);
        using var transport=new PayOsFixture();await using var a=new PaymentApi(database,transport);await using var b=new PaymentApi(database,transport);
        var paid=await Pay(database,a,invoice);using var payer=a.Client();using var payer2=b.Client();
        var history=await Expect(await payer.GetAsync("/api/billing/invoices/"+invoice.InvoiceId+"/transactions"));
        Assert.Equal(paid.Transaction,history.GetProperty("items")[0].GetProperty("paymentTransactionId").GetGuid());
        Assert.False(history.GetProperty("items")[0].TryGetProperty("providerTransactionId",out _));
        using(var denied=a.Client("bo"))await Expect(await denied.GetAsync("/api/billing/invoices/"+invoice.InvoiceId+"/transactions"),HttpStatusCode.Forbidden);
        await Expect(await payer.GetAsync("/api/billing/invoices/"+invoice.InvoiceId+"/transactions?pageSize=101"),HttpStatusCode.BadRequest);
        var responses=await Task.WhenAll(Enumerable.Range(0,10).Select(i=>(i%2==0?payer:payer2).GetAsync("/api/billing/invoices/"+invoice.InvoiceId+"/receipts")));
        var bodies=await Task.WhenAll(responses.Select(x=>Expect(x)));
        Assert.All(bodies,x=>Assert.Equal(1,x.GetArrayLength()));
        Assert.Single(bodies.Select(x=>x[0].GetProperty("receiptId").GetGuid()).Distinct());
        await using var db=database.OpenContext();var receipt=Assert.Single(await db.Receipts.ToArrayAsync());
        Assert.StartsWith("RC-",receipt.ReceiptNumber);Assert.Null(receipt.ObjectKey);
        await Expect(await payer.GetAsync("/api/billing/receipts/"+receipt.ReceiptId));
        await Expect(await payer.GetAsync("/api/billing/invoices/"+invoice.InvoiceId+"/receipts"));
        using var foreign=a.Client("bo");await Expect(await foreign.GetAsync("/api/billing/receipts/"+receipt.ReceiptId),HttpStatusCode.Forbidden);
        await Expect(await payer.PostAsync(TransactionRoute(invoice.InvoiceId,paid.Transaction)+"/receipt",null),HttpStatusCode.NotFound);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Receipt_PendingPaymentsHaveNoReceiptAndManualIssuanceIsUnavailable(){
        await using var database=await fixture.CreateDatabaseAsync();var invoice=await Arrange(database);
        using var transport=new PayOsFixture();await using var api=new PaymentApi(database,transport);var pending=await Pay(database,api,invoice,false);
        Guid transaction;
        await using(var db=database.OpenContext()){
            transaction=Guid.NewGuid();db.PaymentTransactions.Add(new PaymentTransaction{PaymentTransactionId=transaction,
                PaymentIntentId=pending.Intent,PaymentChannelId=BillingTestData.ChannelId,Amount=500000,TransactionType=TransactionType.PAYMENT,Status=PaymentTransactionStatus.PENDING,CreatedAt=DateTimeOffset.UtcNow});
            await db.SaveChangesAsync();
        }
        using var payer=api.Client();using var aa=api.Client("aa-a");
        await Expect(await payer.PostAsync(TransactionRoute(invoice.InvoiceId,transaction)+"/receipt",null),HttpStatusCode.NotFound);
        var missing=await Expect(await payer.GetAsync("/api/billing/invoices/"+invoice.InvoiceId+"/receipts")); Assert.Equal(0,missing.GetArrayLength());
        await using(var db=database.OpenContext()){db.PaymentTransactions.Remove(await db.PaymentTransactions.SingleAsync());await db.SaveChangesAsync();}
        using var provider=api.Client(null);await Expect(await provider.PostAsJsonAsync("/api/billing/payos/webhook",
            PayOsFixture.Webhook(await OrderOf(database,pending.Intent))));
        await using(var db=database.OpenContext())transaction=(await db.PaymentTransactions.SingleAsync()).PaymentTransactionId;
        var foreign=await Arrange(database);
        await Expect(await payer.PostAsync(TransactionRoute(foreign.InvoiceId,transaction)+"/receipt",null),HttpStatusCode.NotFound);
        await using var check=database.OpenContext();Assert.Equal(invoice.InvoiceId,Assert.Single(await check.Receipts.ToArrayAsync()).InvoiceId);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Phase5SwaggerAndRuntimeAuth_AreProtectedWithoutBypass(){
        await using var database=await fixture.CreateDatabaseAsync();await Arrange(database);
        await using var api=new BillingApi(database,controlledIdentity:false,environment:"Development");using var anonymous=api.Client(null);
        var spec=await Expect(await anonymous.GetAsync("/swagger/v1/swagger.json"));
        foreach(var path in new[]{"/api/billing/receipts/{id}"}){
            Assert.True(spec.GetProperty("paths").TryGetProperty(path,out var route));
            Assert.All(route.EnumerateObject(),op=>Assert.True(op.Value.GetProperty("security").GetArrayLength()>0));
        }
        foreach(var path in new[]{"/api/billing/receipts/"+Guid.NewGuid()}){
            await Expect(await anonymous.GetAsync(path),HttpStatusCode.Unauthorized);
            // A malformed non-JWT is rejected before any IAM dependency is consulted.
            using var unconfigured=api.Client("opaque-runtime-probe");await Expect(await unconfigured.GetAsync(path),HttpStatusCode.Unauthorized);
        }
    }
}
