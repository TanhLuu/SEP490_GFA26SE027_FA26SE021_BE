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

public sealed class PaymentApi(TestDatabase database, MoMoFixture transport, ServiceTokens? tokens = null, Dictionary<string,string?>? settings = null) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing"); builder.UseSetting("ConnectionStrings:DefaultConnection", database.ConnectionString);
        builder.ConfigureAppConfiguration((_, config) =>
        {
            var values = tokens?.Settings ?? new Dictionary<string, string?>();
            values["MoMo:RedirectUrl"] = "https://example.invalid/return"; values["MoMo:IpnUrl"] = "https://example.invalid/ipn";
            if (settings is not null) foreach (var entry in settings) values[entry.Key] = entry.Value;
            config.AddInMemoryCollection(values);
        });
        builder.ConfigureServices(services =>
        {
            // End-user fixture is controlled, while service JWT verification and MoMo signing use production adapters.
            services.RemoveAll<IBillingIdentityVerifier>(); services.AddSingleton<IBillingIdentityVerifier,TestIdentityVerifier>();
            services.RemoveAll<IMoMoSecretResolver>(); services.AddSingleton<IMoMoSecretResolver>(transport);
            services.RemoveAll<IMoMoPaymentClient>();
            services.AddSingleton<IMoMoPaymentClient>(new MoMoPaymentClient(new HttpClient(transport, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(30) }, transport));
        });
    }
    public HttpClient Client(string? token = "payer")
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        if (token is not null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
