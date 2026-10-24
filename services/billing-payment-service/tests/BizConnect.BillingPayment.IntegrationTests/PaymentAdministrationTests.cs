using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class PaymentAdministrationTests(PostgreSqlFixture fixture)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    { Converters = { new JsonStringEnumConverter() } };
    [Fact]
    public async Task Journal_is_sa_only_global_filterable_and_paged_and_removed_reconciliation_routes_are_not_exposed()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var now = DateTimeOffset.UtcNow; var invoiceA = Guid.NewGuid(); var invoiceB = Guid.NewGuid(); var platform = Guid.NewGuid();
        await using (var db = database.OpenContext())
        {
            var channel = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.FirstAsync(db.PaymentChannels);
            foreach (var (id, tenant, payee) in new[] { (invoiceA, BillingApi.TenantA, PayeeType.TENANT),
                (invoiceB, BillingApi.TenantB, PayeeType.TENANT), (platform, BillingApi.TenantB, PayeeType.PLATFORM) })
            {
                db.Invoices.Add(new Invoice { InvoiceId = id, TenantId = tenant,
                    InvoiceNumber = "TEST-" + id.ToString("N"), SourceType = payee == PayeeType.PLATFORM ? InvoiceSourceType.PLATFORM_SUBSCRIPTION : InvoiceSourceType.MEMBERSHIP_FEE,
                    SourceId = Guid.NewGuid(), PayerType = payee == PayeeType.PLATFORM ? PayerType.TENANT : PayerType.COMPANY,
                    PayerId = payee == PayeeType.PLATFORM ? tenant : Guid.NewGuid(), PayeeType = payee, PayeeId = payee == PayeeType.TENANT ? tenant : null,
                    Subtotal = 100000, TotalAmount = 100000, PaidAmount = 0, Status = InvoiceStatus.ISSUED,
                    IssuedAt = now, DueAt = now.AddDays(7), CreatedAt = now, UpdatedAt = now });
                var intent = new PaymentIntent { PaymentIntentId = Guid.NewGuid(), InvoiceId = id, PaymentChannelId = channel.PaymentChannelId,
                    ClientRequestId = Guid.NewGuid(), RequestedAmount = 100000, Status = PaymentIntentStatus.PENDING,
                    ProviderReference = id.ToString("N"), ProviderSyncedAt = now, ProviderAmountPaid = id == invoiceA ? 100000 : 0,
                    ProviderStatus = id == invoiceA ? "PAID" : "PENDING", CreatedAt = now, UpdatedAt = now };
                db.PaymentIntents.Add(intent);
                db.PaymentTransactions.Add(new PaymentTransaction { PaymentTransactionId = Guid.NewGuid(), PaymentIntentId = intent.PaymentIntentId,
                    PaymentChannelId = channel.PaymentChannelId, ProviderTransactionId = "test-" + id.ToString("N"),
                    TransactionType = TransactionType.PAYMENT, Status = PaymentTransactionStatus.PENDING,
                    Amount = 100000, CreatedAt = now, OccurredAt = now });
            }
            await db.SaveChangesAsync();
        }
        await using (var probe = database.OpenContext())
        {
            var direct = await new PaymentAdministrationStore(probe).TransactionsAsync(
                new(null, null, null, now.AddDays(-1), now.AddDays(1), 1, 20), default);
            Assert.Equal(3, direct.Total);
        }
        await using var api = new BillingApi(database);
        using var sa = api.CreateClient(); sa.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "sa");
        using var aa = api.CreateClient(); aa.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "aa-a");
        using var business = api.CreateClient(); business.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "bo");
        var journal = (await sa.GetFromJsonAsync<Page<TransactionLogRow>>("/api/admin/billing/transactions", Json))!;
        Assert.Equal(3, journal.Total); Assert.Contains(journal.Items, x => x.TenantId == BillingApi.TenantA);
        Assert.Contains(journal.Items, x => x.TenantId == BillingApi.TenantB);
        Assert.Equal(2, (await sa.GetFromJsonAsync<Page<TransactionLogRow>>($"/api/admin/billing/transactions?tenantId={BillingApi.TenantB}", Json))!.Total);
        Assert.Equal(HttpStatusCode.Forbidden, (await aa.GetAsync("/api/admin/billing/transactions")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await business.GetAsync("/api/admin/billing/transactions")).StatusCode);
        var first = (await sa.GetFromJsonAsync<Page<TransactionLogRow>>("/api/admin/billing/transactions?pageSize=1", Json))!;
        var second = (await sa.GetFromJsonAsync<Page<TransactionLogRow>>("/api/admin/billing/transactions?pageSize=1&page=2", Json))!;
        Assert.Equal(3, first.Total); Assert.Single(first.Items); Assert.Single(second.Items);
        Assert.NotEqual(first.Items[0].PaymentTransactionId, second.Items[0].PaymentTransactionId);
        Assert.Equal(0, (await sa.GetFromJsonAsync<Page<TransactionLogRow>>("/api/admin/billing/transactions?status=SUCCEEDED", Json))!.Total);
        Assert.Equal(platform, Assert.Single((await sa.GetFromJsonAsync<Page<TransactionLogRow>>("/api/admin/billing/transactions?sourceType=PLATFORM_SUBSCRIPTION", Json))!.Items).InvoiceId);
        var from = Uri.EscapeDataString(now.AddDays(-3).ToString("O"));
        var to = Uri.EscapeDataString(now.AddDays(-2).ToString("O"));
        Assert.Equal(0, (await sa.GetFromJsonAsync<Page<TransactionLogRow>>($"/api/admin/billing/transactions?from={from}&to={to}", Json))!.Total);
        foreach (var client in new[] { sa, aa, business })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/billing/reconciliation")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"/api/billing/reconciliation/{invoiceA}/synchronize", null)).StatusCode);
        }
    }
}
