using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class FinanceWorkspaceTests(PostgreSqlFixture fixture)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    { Converters = { new JsonStringEnumConverter() } };
    private const string Url = "/api/admin/billing/finance/invoices";

    [Fact]
    public async Task InvoiceWorkspaceIncludesUnpaidRowsKeepsTotalsSeparateAndPreservesEveryPaymentRecord()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var now = new DateTimeOffset(2026,10,24,12,0,0,TimeSpan.Zero);
        var paid = Guid.NewGuid(); var association = Guid.NewGuid(); var unpaid = Guid.NewGuid(); var pending = Guid.NewGuid();
        await using (var db = database.OpenContext())
        {
            var channel = await db.PaymentChannels.FirstAsync();
            foreach (var (id, source, total, paidAmount) in new[] {
                (paid,InvoiceSourceType.PLATFORM_SUBSCRIPTION,1000000m,1000000m),
                (association,InvoiceSourceType.MEMBERSHIP_FEE,200000m,200000m),
                (unpaid,InvoiceSourceType.PLATFORM_SUBSCRIPTION,300000m,0m),
                (pending,InvoiceSourceType.EVENT_FEE,100000m,0m) })
            {
                var platform = source == InvoiceSourceType.PLATFORM_SUBSCRIPTION;
                var tenant = id == association ? BillingApi.TenantB : BillingApi.TenantA;
                db.Invoices.Add(new Invoice { InvoiceId=id,TenantId=tenant,InvoiceNumber="FIN-"+id.ToString("N"),
                    SourceType=source,SourceId=Guid.NewGuid(),PayerType=platform?PayerType.TENANT:PayerType.COMPANY,
                    PayerId=platform?tenant:Guid.NewGuid(),PayeeType=platform?PayeeType.PLATFORM:PayeeType.TENANT,
                    PayeeId=platform?null:tenant,Subtotal=total,TotalAmount=total,PaidAmount=paidAmount,
                    Status=paidAmount>0?InvoiceStatus.PAID:InvoiceStatus.ISSUED,CreatedAt=now,UpdatedAt=now,IssuedAt=now,DueAt=now.AddDays(7),
                    PaidAt=paidAmount==0?null:id==paid?new(2026,10,24,16,59,59,TimeSpan.Zero):new(2026,10,24,17,0,0,TimeSpan.Zero) });
            }
            PaymentIntent Intent(Guid invoice, PaymentIntentStatus status, string order, int minutes) => new() {
                PaymentIntentId=Guid.NewGuid(),InvoiceId=invoice,PaymentChannelId=channel.PaymentChannelId,ClientRequestId=Guid.NewGuid(),
                RequestedAmount=invoice==paid?1000000:100000,Status=status,ProviderReference=order,CreatedAt=now.AddMinutes(minutes),UpdatedAt=now,
                ProviderStatus=invoice==pending?"PAID":status.ToString(),ProviderAmountPaid=invoice==pending?100000:0,
                ProviderDetails="{\"description\":\"Test only\",\"clientSecret\":\"must-not-leak\"}" };
            var old = Intent(paid,PaymentIntentStatus.CANCELLED,"111111",-10);
            var success = Intent(paid,PaymentIntentStatus.SUCCEEDED,"222222",0);
            var unverified = Intent(pending,PaymentIntentStatus.PENDING,"333333",0);
            db.PaymentIntents.AddRange(old,success,unverified);
            var firstTransaction = Guid.NewGuid();
            foreach (var (id, reference) in new[] { (firstTransaction,"bank-finance-one"),(Guid.NewGuid(),"bank-finance-two") })
                db.PaymentTransactions.Add(new() { PaymentTransactionId=id,PaymentIntentId=success.PaymentIntentId,
                    PaymentChannelId=channel.PaymentChannelId,ProviderTransactionId=reference,TransactionType=TransactionType.PAYMENT,
                    Status=PaymentTransactionStatus.SUCCEEDED,Amount=500000,CreatedAt=now,OccurredAt=now,VerifiedAt=now });
            db.PaymentTransactions.Add(new() { PaymentTransactionId=Guid.NewGuid(),PaymentIntentId=null,PaymentChannelId=channel.PaymentChannelId,
                ProviderTransactionId="legacy-unlinked",TransactionType=TransactionType.PAYMENT,Status=PaymentTransactionStatus.SUCCEEDED,
                Amount=70000,CreatedAt=now,OccurredAt=now,VerifiedAt=now });
            db.Receipts.Add(new() { ReceiptId=Guid.NewGuid(),InvoiceId=paid,PaymentTransactionId=firstTransaction,ReceiptNumber="RC-FINANCE-1",IssuedAt=now });
            await db.SaveChangesAsync();
        }
        await using var api = new BillingApi(database);
        using var sa = api.Client("sa");
        var page = (await sa.GetFromJsonAsync<FinanceInvoicePage>(Url+"?pageSize=1",Json))!;
        Assert.Single(page.Items); Assert.Equal(4,page.Total); Assert.Equal(4,page.Summary.InvoiceCount);
        Assert.Equal(2,page.Summary.UnpaidInvoiceCount);Assert.Equal(2,page.Summary.PaidInvoiceCount);
        Assert.Equal(400000,page.Summary.RemainingAmount);Assert.Equal(1000000,page.Summary.PlatformReceivedAmount);
        Assert.Equal(200000,page.Summary.AssociationReceivedAmount);
        Assert.Equal("legacy-unlinked",Assert.Single(page.UnlinkedTransactions.Items).ProviderTransactionId);
        var all = (await sa.GetFromJsonAsync<FinanceInvoicePage>(Url,Json))!;
        Assert.Contains(all.Items, x=>x.Invoice.TenantId==BillingApi.TenantB);
        var tenantOnly = (await sa.GetFromJsonAsync<FinanceInvoicePage>(Url+$"?tenantId={BillingApi.TenantB}",Json))!;
        Assert.Equal(association,Assert.Single(tenantOnly.Items).Invoice.InvoiceId);
        var none = (await sa.GetFromJsonAsync<FinanceInvoicePage>(Url+"?status=VOID",Json))!;
        Assert.Empty(none.Items);Assert.Equal(0,none.Summary.InvoiceCount);Assert.Equal(0,none.Summary.PlatformReceivedAmount);
        Assert.Equal(1,none.UnlinkedTransactions.Total); // Global exception records never masquerade as invoice-filter matches.
        var empty = Assert.Single(all.Items,x=>x.Invoice.InvoiceId==unpaid);
        Assert.Equal(0,empty.AttemptCount);Assert.Equal(0,empty.VerifiedTransactionCount);Assert.True(empty.CanCancel);
        var collected = Assert.Single(all.Items,x=>x.Invoice.InvoiceId==paid);
        Assert.Equal(2,collected.AttemptCount);Assert.Equal(2,collected.VerifiedTransactionCount);
        var waiting = Assert.Single(all.Items,x=>x.Invoice.InvoiceId==pending);
        Assert.Equal(InvoiceStatus.ISSUED,waiting.Invoice.Status);Assert.Equal(0,waiting.Invoice.PaidAmount);Assert.False(waiting.CanCancel);
        var detail = (await sa.GetFromJsonAsync<FinanceInvoiceDetail>($"{Url}/{paid}?pageSize=1&attemptPage=2&transactionPage=2",Json))!;
        Assert.Equal(2,detail.Attempts.Total);Assert.Single(detail.Attempts.Items);Assert.Equal(PaymentIntentStatus.CANCELLED,detail.Attempts.Items[0].Attempt.Status);
        Assert.Equal(2,detail.Transactions.Total);Assert.Single(detail.Transactions.Items);Assert.Single(detail.Receipts);
        var json = await sa.GetStringAsync($"{Url}/{paid}");Assert.DoesNotContain("must-not-leak",json);Assert.DoesNotContain("providerDetailsJson",json,StringComparison.OrdinalIgnoreCase);
        var search = (await sa.GetFromJsonAsync<FinanceInvoicePage>(Url+"?search=bank-finance-two",Json))!;
        Assert.Equal(paid,Assert.Single(search.Items).Invoice.InvoiceId);
        var day = (await sa.GetFromJsonAsync<FinanceInvoicePage>(Url+"?dateField=PAID&fromDate=2026-10-24&toDate=2026-10-24",Json))!;
        Assert.Equal(paid,Assert.Single(day.Items).Invoice.InvoiceId);
        var next = (await sa.GetFromJsonAsync<FinanceInvoicePage>(Url+"?pageSize=1&page=2",Json))!;
        Assert.NotEqual(page.Items[0].Invoice.InvoiceId,next.Items[0].Invoice.InvoiceId);
        foreach (var handle in new[] { "aa-a","bo","custom" })
        {
            using var denied = api.Client(handle);
            Assert.Equal(HttpStatusCode.Forbidden,(await denied.GetAsync(Url)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,(await denied.GetAsync($"{Url}/{paid}")).StatusCode);
        }
        Assert.Equal(HttpStatusCode.NotFound,(await sa.GetAsync($"{Url}/{Guid.NewGuid()}")).StatusCode);
    }
}
