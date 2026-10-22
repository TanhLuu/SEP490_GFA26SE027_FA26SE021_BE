using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class AssociationReconciliationTests(PostgreSqlFixture fixture)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    [Fact]
    public async Task Aa_reconciles_only_own_payos_invoices_and_resynchronization_never_calls_provider_for_another_owner()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var invoiceA = Guid.NewGuid(); var invoiceB = Guid.NewGuid(); var platform = Guid.NewGuid();
        var intentA = Guid.NewGuid(); var now = DateTimeOffset.UtcNow;
        await using (var db = database.OpenContext())
        {
            var channel = await db.PaymentChannels.FirstAsync();
            foreach (var (id, tenant, payee) in new[] { (invoiceA, BillingApi.TenantA, PayeeType.TENANT),
                (invoiceB, BillingApi.TenantB, PayeeType.TENANT), (platform, BillingApi.TenantA, PayeeType.PLATFORM) })
            {
                db.Invoices.Add(new Invoice { InvoiceId = id, TenantId = tenant, InvoiceNumber = "TEST-" + id.ToString("N"),
                    SourceType = payee == PayeeType.PLATFORM ? InvoiceSourceType.PLATFORM_SUBSCRIPTION : InvoiceSourceType.MEMBERSHIP_FEE,
                    SourceId = Guid.NewGuid(), PayerType = payee == PayeeType.PLATFORM ? PayerType.TENANT : PayerType.COMPANY,
                    PayerId = Guid.NewGuid(), PayeeType = payee, PayeeId = payee == PayeeType.TENANT ? tenant : null,
                    Subtotal = 100000, TotalAmount = 100000, Status = InvoiceStatus.ISSUED, IssuedAt = now, DueAt = now.AddDays(7), CreatedAt = now, UpdatedAt = now });
                db.PaymentIntents.Add(new PaymentIntent { PaymentIntentId = id == invoiceA ? intentA : Guid.NewGuid(), InvoiceId = id,
                    PaymentChannelId = channel.PaymentChannelId, ClientRequestId = Guid.NewGuid(), RequestedAmount = 100000,
                    Status = PaymentIntentStatus.PENDING, ProviderReference = id.ToString("N"), ProviderAmountPaid = 100000,
                    ProviderStatus = "PAID", ProviderSyncedAt = now, CreatedAt = now, UpdatedAt = now });
            }
            await db.SaveChangesAsync();
        }
        var sync = new Sync { OnSync = async intentId => {
            Assert.Equal(intentA, intentId);
            await using var db = database.OpenContext(); var intent = await db.PaymentIntents.SingleAsync(x => x.PaymentIntentId == intentId);
            intent.ProviderAmountPaid = 0; intent.ProviderStatus = "PENDING"; intent.ProviderSyncedAt = DateTimeOffset.UtcNow; await db.SaveChangesAsync();
        } };
        await using var baseApi = new BillingApi(database);
        await using var api = baseApi.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        { services.RemoveAll<IAssociationPaymentSynchronization>(); services.AddSingleton<IAssociationPaymentSynchronization>(sync); }));
        using var aa = api.CreateClient(); aa.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "aa-a");
        using var sa = api.CreateClient(); sa.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "sa");
        using var business = api.CreateClient(); business.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "bo");
        const string root = "/api/billing/reconciliation";
        var page = (await aa.GetFromJsonAsync<Page<AssociationReconciliationRow>>(root, Json))!;
        var row = Assert.Single(page.Items); Assert.Equal(invoiceA, row.InvoiceId); Assert.Equal("DISCREPANCY", row.Assessment);
        Assert.Single(row.PayOsAttempts); Assert.Contains("PROVIDER_AMOUNT_MISMATCH", row.Differences);
        Assert.Equal(HttpStatusCode.Forbidden, (await aa.GetAsync($"{root}?tenantId={BillingApi.TenantB}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await aa.PostAsync($"{root}/{invoiceB}/synchronize", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await aa.PostAsync($"{root}/{platform}/synchronize", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sa.GetAsync(root)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await business.GetAsync(root)).StatusCode);
        Assert.Equal(0, sync.Calls);
        var response = await aa.PostAsync($"{root}/{invoiceA}/synchronize", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var synchronized = (await response.Content.ReadFromJsonAsync<AssociationReconciliationRow>(Json))!;
        Assert.Equal("MATCHED", synchronized.Assessment); Assert.Equal(InvoiceStatus.ISSUED, synchronized.Status);
        Assert.Equal(1, sync.Calls); Assert.Equal(BillingApi.TenantA, sync.Tenant);
    }
    private sealed class Sync : IAssociationPaymentSynchronization
    {
        public int Calls; public Guid Tenant; public Func<Guid, Task>? OnSync;
        public async Task SynchronizeAsync(Guid tenantId, Guid intentId, CancellationToken ct) { Calls++; Tenant = tenantId; if (OnSync != null) await OnSync(intentId); }
    }
}
