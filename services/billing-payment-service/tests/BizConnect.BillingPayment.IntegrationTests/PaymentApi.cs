using System.Net.Http.Headers;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Infrastructure.Payments;
using BizConnect.BillingPayment.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BizConnect.BillingPayment.IntegrationTests;

public sealed class PaymentApi(TestDatabase database, PayOsFixture transport, ServiceTokens? tokens = null, Dictionary<string,string?>? settings = null) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Payments:Synchronization:Enabled", "false");
        builder.UseEnvironment("Testing"); builder.UseSetting("ConnectionStrings:DefaultConnection", database.ConnectionString);
        builder.ConfigureAppConfiguration((_, config) =>
        {
            var values = tokens?.Settings ?? new Dictionary<string, string?>();
            values["Payments:Synchronization:Enabled"] = "false";
            values["TenantSchemas:Mode"] = "Shared";
            values["PayOS:ReturnUrl"] = "https://example.invalid/return"; values["PayOS:CancelUrl"] = "https://example.invalid/cancel";
            values["PayOSCredentials:FixtureOwnership:Reference"] = "secret://fixture/payos";
            values["PayOSCredentials:FixtureOwnership:TenantId"] = BillingApi.TenantA.ToString("D");
            if (settings is not null) foreach (var entry in settings) values[entry.Key] = entry.Value;
            config.AddInMemoryCollection(values);
        });
        builder.ConfigureServices(services =>
        {
            // End-user fixture is controlled, while service JWT verification and PayOS signing use production adapters.
            services.RemoveAll<IBillingIdentityVerifier>(); services.AddSingleton<IBillingIdentityVerifier,TestIdentityVerifier>();
            services.RemoveAll<IPayOsSecretResolver>(); services.AddSingleton<IPayOsSecretResolver>(transport);
            services.RemoveAll<IPaymentActivityGuard>();
            services.AddSingleton<IPaymentActivityGuard, ActivePaymentActivity>();
            services.RemoveAll<ITenantActivityGuard>();
            services.AddSingleton<ITenantActivityGuard, ActivePaymentActivity>();
            services.RemoveAll<IPayOsClient>();
            services.AddSingleton<IPayOsClient>(new PayOsClient(new HttpClient(transport, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(30) }, transport));
        });
    }
    public HttpClient Client(string? token = "payer")
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        if (token is not null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
