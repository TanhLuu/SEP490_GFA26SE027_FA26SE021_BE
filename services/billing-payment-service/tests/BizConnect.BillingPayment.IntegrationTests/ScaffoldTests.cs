using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

public sealed class ScaffoldTests
{
    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task DevelopmentSwagger_ExposesConfigurationInvoiceAndMoMoApis_WithoutDatabaseOrProvider()
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Port=1;Database=billing_payment_db;Username=test;Password=test;Timeout=1");
        });
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var paths = json.RootElement.GetProperty("paths").EnumerateObject().ToArray();
        Assert.NotEmpty(paths);
        Assert.All(paths, path => Assert.NotEmpty(path.Value.EnumerateObject()));
        Assert.Contains(paths, path => path.Name == "/api/system/info");
        Assert.Contains(paths, path => path.Name == "/api/billing/refunds/{id}/execute");
        Assert.Contains(paths, path => path.Name == "/api/billing/receipts/{id}");
        Assert.Contains(paths, path => path.Name == "/api/billing/reconciliations");
        Assert.Contains(paths, path => path.Name == "/api/billing/momo/ipn");
        Assert.Contains(paths, path => path.Name == "/api/billing/invoices/{invoiceId}/payment-intents");
        Assert.Contains(paths, path => path.Name == "/api/billing/payment-intents/{id}/refresh");
        var ipn = json.RootElement.GetProperty("paths").GetProperty("/api/billing/momo/ipn").GetProperty("post");
        Assert.False(ipn.TryGetProperty("security", out _));
        Assert.False(json.RootElement.TryGetProperty("security", out _));
        Assert.EndsWith("/MoMoIpn", ipn.GetProperty("requestBody").GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString());
        var selectors = json.RootElement.GetProperty("paths").GetProperty("/api/billing/charge-rules").GetProperty("get").GetProperty("parameters");
        Assert.Contains(selectors.EnumerateArray(), value => value.GetProperty("name").GetString() == "iamScopeType");
        Assert.Contains(selectors.EnumerateArray(), value => value.GetProperty("name").GetString() == "iamScopeId");
        var internalOperation = json.RootElement.GetProperty("paths").GetProperty("/api/internal/billing/membership-fee-invoices").GetProperty("post");
        Assert.False(internalOperation.TryGetProperty("parameters", out var serviceParameters) && serviceParameters.EnumerateArray().Any(value => value.GetProperty("name").GetString() == "iamScopeType"));
        using var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        using var info = await client.GetAsync("/api/system/info");
        Assert.Equal(HttpStatusCode.OK, info.StatusCode);
    }
}