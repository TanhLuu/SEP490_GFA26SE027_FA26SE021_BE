using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Infrastructure.External;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.Caching;
using BizConnect.Persistence;
using BizConnect.Tenancy;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

namespace BizConnect.BillingPayment.IntegrationTests.Fixtures;

public sealed class BillingWebApplicationFactory(PostgreSqlFixture fixture) : WebApplicationFactory<Program>
{
    public TestPayOsSecretResolver SecretResolver { get; } = new();
    public TestPayOsHandler PayOsHandler { get; } = new();
    public CommitFailureInterceptor CommitFailure { get; } = new();
    public TestReceivingAccountServices ReceivingAccounts { get; } = new();
    public string ApplicationConnectionString => fixture.ApplicationConnectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        var connString = fixture.ApplicationConnectionString;

        builder.UseSetting("ConnectionStrings:DefaultConnection", connString);
        builder.UseSetting("ConnectionStrings:DatabaseAdmin", fixture.Container.GetConnectionString());
        builder.UseSetting("Database:AutoMigrate", "true");
        builder.UseSetting("RabbitMQ:Enabled", "false");
        builder.UseSetting("Redis:Cache:Enabled", "false");
        builder.UseSetting("Redis:Control:Enabled", "false");
        builder.UseSetting("IntegrationRetention:Enabled", "false");
        builder.UseSetting("Payments:Synchronization:Enabled", "false");
        builder.UseSetting("CredentialEncryption:CurrentKeyVersion", "v1");
        builder.UseSetting("CredentialEncryption:Keys:v1", Convert.ToBase64String(new byte[32]));
        builder.UseSetting("PayOS:BaseUrl", "https://api-merchant.payos.vn/");
        builder.UseSetting("PayOS:ReturnUrl", "https://example.com/association/return");
        builder.UseSetting("PayOS:CancelUrl", "https://example.com/association/cancel");

        builder.ConfigureTestServices(services =>
        {
            // Preserve database startup; background jobs are tested separately.
            foreach (var descriptor in services.Where(x => x.ServiceType == typeof(IHostedService)
                && x.ImplementationType != typeof(OwnedDatabaseStartup<BillingPaymentDbContext>)).ToArray())
                services.Remove(descriptor);
            // EF Core 8 retains the first options factory when AddDbContext is called again.
            // Replace only these options and preserve the production tenancy/cache interceptors.
            services.RemoveAll<DbContextOptions<BillingPaymentDbContext>>();
            services.AddDbContext<BillingPaymentDbContext>((sp, options) => options.UseNpgsql(connString)
                .WithRedisInvalidation(sp).UseTenantSession(sp).AddInterceptors(CommitFailure));

            services.RemoveAll<IBillingIdentityVerifier>();
            services.AddSingleton<IBillingIdentityVerifier, TestBillingIdentityVerifier>();

            services.RemoveAll<IPayOsSecretResolver>();
            services.AddSingleton<IPayOsSecretResolver>(SecretResolver);

            services.RemoveAll<IPayOsClient>();
            services.AddSingleton<IPayOsClient>(_ => new PayOsClient(new HttpClient(PayOsHandler), SecretResolver));

            services.RemoveAll<IPayOsAccountProbe>();
            services.RemoveAll<IWebhookRegistrar>();
            services.RemoveAll<IStepUpVerifier>();
            services.AddSingleton<IPayOsAccountProbe>(ReceivingAccounts);
            services.AddSingleton<IWebhookRegistrar>(ReceivingAccounts);
            services.AddSingleton<IStepUpVerifier>(ReceivingAccounts);

            services.RemoveAll<IPaymentActivityGuard>();
            services.RemoveAll<ITenantActivityGuard>();
            services.AddSingleton<IPaymentActivityGuard, TestPaymentActivityGuard>();
            services.AddSingleton<ITenantActivityGuard, TestPaymentActivityGuard>();
        });
    }
}
