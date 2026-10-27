using BizConnect.Persistence;
using BizConnect.Tenancy;
using BizConnect.Caching;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Infrastructure.Invoices;
using BizConnect.BillingPayment.Infrastructure.Configuration;
using BizConnect.BillingPayment.Infrastructure.Identity;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.BillingPayment.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services,IConfiguration configuration)
    {
        services.AddIntegrationRetention<BillingPaymentDbContext>(configuration);
        var connectionString=configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        services.AddTenantSession();
        services.AddDbContext<BillingPaymentDbContext>((sp, options) => options.UseNpgsql(connectionString).WithRedisInvalidation(sp).UseTenantSession(sp));
        services.AddScoped<IBillingConfigurationStore,BillingConfigurationStore>();
        services.AddScoped<IPaymentChannelAdministrationStore,PaymentChannelAdministrationStore>();
        services.AddScoped<IMerchantStore,MerchantStore>();
        services.AddSingleton<IMerchantCipher,Payments.MerchantCipher>();
        services.AddScoped<IMerchantCredentialSource,Payments.MerchantCredentialSource>();
        services.AddScoped<IMerchantReadiness,Payments.MerchantReadiness>();
        // PayOS waits for its test delivery to the webhook before answering confirm-webhook.
        services.AddHttpClient<IWebhookRegistrar,Payments.PayOsWebhookRegistrar>(client =>
        { client.Timeout = TimeSpan.FromSeconds(30); client.MaxResponseContentBufferSize = 65536; })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RedactLoggedHeaders(["x-api-key", "x-client-id"]);
        services.AddScoped<IInvoiceStore,InvoiceStore>();
        services.AddScoped<IAssociationRevenueStore,AssociationRevenueStore>();
        services.AddScoped<IAssociationBillingOverviewStore,AssociationBillingOverviewStore>();
        services.AddScoped<BizConnect.BillingPayment.Application.Finance.IPaymentAdministrationStore,PaymentAdministrationStore>();
        services.AddScoped<BizConnect.BillingPayment.Application.Finance.IFinanceWorkspaceStore,BizConnect.BillingPayment.Infrastructure.Finance.FinanceWorkspaceStore>();
        services.AddSingleton<IBillingServiceIdentityVerifier,JwtBillingServiceIdentityVerifier>();
        services.AddScoped<BizConnect.BillingPayment.Application.Payments.IPaymentStore,BizConnect.BillingPayment.Infrastructure.Payments.PaymentStore>();
        // SA selects the active channel; `Payments:Provider` is the compatibility fallback.
        services.AddSingleton<BizConnect.BillingPayment.Application.Payments.IPaymentProviderSelection,BizConnect.BillingPayment.Infrastructure.Payments.ConfiguredPaymentProviderSelection>();
        services.AddScoped<BizConnect.BillingPayment.Application.Payments.IPayOsRuntime,BizConnect.BillingPayment.Infrastructure.Payments.PayOsRuntime>();
        services.AddScoped<BizConnect.BillingPayment.Application.Payments.IPayOsSecretResolver,BizConnect.BillingPayment.Infrastructure.Payments.ConfigurationPayOsSecretResolver>();
        services.AddHttpClient<BizConnect.BillingPayment.Application.Payments.IPayOsClient,BizConnect.BillingPayment.Infrastructure.Payments.PayOsClient>(client =>
        { client.Timeout = TimeSpan.FromSeconds(30); client.MaxResponseContentBufferSize = 65536; })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RedactLoggedHeaders(["x-api-key"]);
        services.AddHttpClient<BizConnect.BillingPayment.Application.Payments.IPaymentActivityGuard, Payments.PaymentActivityClient>(client =>
        { client.Timeout = TimeSpan.FromSeconds(5); client.MaxResponseContentBufferSize = 16384; })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            .RemoveAllLoggers();
        services.AddHttpClient<BizConnect.BillingPayment.Application.Payments.ITenantActivityGuard, Payments.PaymentActivityClient>(client =>
        { client.Timeout = TimeSpan.FromSeconds(5); client.MaxResponseContentBufferSize = 16384; })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            .RemoveAllLoggers();
        services.AddHttpContextAccessor();
        services.AddHttpClient<IBillingIdentityVerifier, IamBillingIdentityVerifier>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(5);
            client.MaxResponseContentBufferSize = 262144;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
          .RedactLoggedHeaders(["Authorization"]);
        services.AddScoped<BizConnect.BillingPayment.Application.Finance.IFinancialStore,BizConnect.BillingPayment.Infrastructure.Finance.FinancialStore>();
        services.AddSingleton(Delivery.RabbitMqOptions.Read(configuration));
        services.AddSingleton<Delivery.RabbitMqConnection>();
        services.AddSingleton<BizConnect.BillingPayment.Application.Delivery.IEventTransport, Delivery.RabbitMqEventTransport>();
        services.AddSingleton<Delivery.RabbitMqInboxAdapter>();
        services.AddHostedService<Delivery.RabbitMqInboxWorker>();
        services.AddScoped<BizConnect.BillingPayment.Application.Payments.IPaymentSynchronizationQueue, Payments.PaymentSynchronizationQueue>();
        services.AddHostedService<Payments.PaymentSynchronizationWorker>();
        services.AddHostedService<Finance.AutomaticReceiptWorker>();
        services.AddScoped<BizConnect.BillingPayment.Application.Delivery.IOutboxStore, Delivery.OutboxStore>();
        services.AddScoped<BizConnect.BillingPayment.Application.Delivery.OutboxPublisher>();
        services.AddScoped<BizConnect.BillingPayment.Application.Delivery.IInboxProcessor, Delivery.InboxProcessor>();
        services.AddHealthChecks().AddCheck<Delivery.DeliveryReadiness>("billing-readiness", tags: new[] { "readiness" });
        services.AddSingleton<Microsoft.Extensions.Hosting.IHostedService>(provider => new Delivery.BillingDeliveryWorker(
                provider.GetRequiredService<IServiceScopeFactory>(), configuration, provider.GetRequiredService<TimeProvider>(),
                provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<Delivery.BillingDeliveryWorker>>()));
        services.AddScoped<BizConnect.BillingPayment.Application.Insights.IInsightsReader,Persistence.InsightsReader>();
        services.AddScoped<BizConnect.BillingPayment.Application.Insights.IEngagementPaymentReader,Persistence.EngagementPaymentReader>();
        return services;
    }
}
