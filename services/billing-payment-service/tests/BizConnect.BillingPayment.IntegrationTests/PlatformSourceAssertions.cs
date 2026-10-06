using System.Net;
using System.Net.Http.Json;
using BizConnect.BillingPayment.Testing;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

public sealed class PlatformSourceAssertions(PostgreSqlFixture fixture)
{
    public async Task Trusted_source_is_scoped_immutable_and_uses_separate_key()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        using var company = new ServiceTokens();
        using var platform = new ServiceTokens();
        using var provider = new MoMoFixture();
        var settings = platform.Settings.ToDictionary(x => x.Key.Replace("BillingServiceAuthentication:", "BillingPlatformServiceAuthentication:"), x => x.Value);
        await using var api = new PaymentApi(database, provider, company, settings);
        const string route = "/api/internal/billing/platform-subscription-invoices";
        var request = new { subscriptionId = Guid.NewGuid(), tenantId = BillingApi.TenantA, planVersionId = Guid.NewGuid(),
            amount = 500000, currency = "VND", billingPeriod = "MONTHLY", operation = "INITIAL", dueAt = DateTimeOffset.UtcNow.AddDays(14) };
        using var permitted = api.Client(platform.Token(service: "platform-tenant-service", tenant: BillingApi.TenantA,
            scope: "billing.platform-subscription.create billing.platform-subscription.read billing.platform-subscription.pay"));
        var created = await permitted.PostAsJsonAsync(route, request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdInvoice = await created.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        using var tenantAdmin = api.Client("aa-a");
        Assert.Equal(HttpStatusCode.Forbidden, (await tenantAdmin.PostAsJsonAsync(
            $"/api/billing/invoices/{createdInvoice.GetProperty("invoiceId").GetGuid()}/void?tenantId={request.tenantId}",
            new { version = createdInvoice.GetProperty("version").GetInt64(), reason = "Attempted Platform source edit" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await permitted.PostAsJsonAsync(route, request)).StatusCode);
        var changed = new { request.subscriptionId, request.tenantId, request.planVersionId, amount = 1, request.currency, request.billingPeriod, request.operation, request.dueAt };
        Assert.Equal(HttpStatusCode.Conflict, (await permitted.PostAsJsonAsync(route, changed)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await permitted.GetAsync(route + "/by-source/" + request.subscriptionId + "?tenantId=" + request.tenantId)).StatusCode);
        using var wrongKey = api.Client(company.Token(service: "platform-tenant-service", tenant: BillingApi.TenantA, scope: "billing.platform-subscription.create"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await wrongKey.PostAsJsonAsync(route, request)).StatusCode);
        using var wrongTenant = api.Client(platform.Token(service: "platform-tenant-service", tenant: BillingApi.TenantB, scope: "billing.platform-subscription.create"));
        Assert.Equal(HttpStatusCode.Forbidden, (await wrongTenant.PostAsJsonAsync(route, request)).StatusCode);
        using var noPermission = api.Client(platform.Token(service: "platform-tenant-service", tenant: BillingApi.TenantA, scope: "billing.platform-subscription.read"));
        Assert.Equal(HttpStatusCode.Forbidden, (await noPermission.PostAsJsonAsync(route, request)).StatusCode);
        Assert.Empty(provider.Requests);
    }
}
