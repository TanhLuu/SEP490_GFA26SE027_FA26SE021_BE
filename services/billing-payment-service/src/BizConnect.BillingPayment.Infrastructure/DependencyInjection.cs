using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.Infrastructure.External;
using BizConnect.BillingPayment.Infrastructure.Messaging;
using BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Application.Features.Insights;
using BizConnect.BillingPayment.Application.Features.AssociationBillingOverview;
using BizConnect.BillingPayment.Application.Features.AssociationRevenue;
using BizConnect.BillingPayment.Application.Features.FinanceWorkspace;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.Persistence;
using BizConnect.Tenancy;
using BizConnect.Caching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.BillingPayment.Infrastructure;
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<BizConnect.BillingPayment.Application.Features.Receipts.IAutomaticReceiptStore, Persistence.Stores.AutomaticReceiptStore>();
        services.AddScoped<BillingActor>();
        services.AddScoped<IBillingActor>(p => p.GetRequiredService<BillingActor>());
        services.AddScoped<BillingServiceActor>();
        services.AddScoped<IBillingServiceActor>(p => p.GetRequiredService<BillingServiceActor>());
        services.AddIntegrationRetention<BillingPaymentDbContext>(configuration);
        var connectionString = configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        services.AddTenantSession();
        services.AddDbContext<BillingPaymentDbContext>((sp, options) => options.UseNpgsql(connectionString).WithRedisInvalidation(sp).UseTenantSession(sp));
        services.AddScoped<IPayoutAccountStore, PayoutAccountStore>();
        services.AddSingleton<IMerchantCipher, BizConnect.BillingPayment.Infrastructure.External.MerchantCipher>();
        services.AddScoped<IPayoutAccountSource, BizConnect.BillingPayment.Infrastructure.External.PayoutAccountSource>();
        services.AddSingleton<BizConnect.BillingPayment.Application.Common.IStepUpVerifier, BizConnect.BillingPayment.Infrastructure.External.IamStepUpVerifier>();
        // PayOS waits for its test delivery to the webhook before answering confirm-webhook.
        services.AddHttpClient<IWebhookRegistrar, BizConnect.BillingPayment.Infrastructure.External.PayOsWebhookRegistrar>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.MaxResponseContentBufferSize = 65536;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RedactLoggedHeaders(["x-api-key", "x-client-id"]);
        services.AddScoped<BizConnect.BillingPayment.Application.Features.Invoices.IInvoiceStore, InvoiceStore>();
        services.AddScoped<BizConnect.BillingPayment.Application.Features.Invoices.IInvoiceSourceStore, InvoiceStore>();
        services.AddScoped<IAssociationRevenueStore, AssociationRevenueStore>();
        services.AddScoped<IAssociationBillingOverviewStore, AssociationBillingOverviewStore>();
        services.AddScoped<BizConnect.BillingPayment.Application.Features.FinanceWorkspace.IFinanceWorkspaceStore, BizConnect.BillingPayment.Infrastructure.Persistence.Stores.FinanceWorkspaceStore>();
        services.AddSingleton<IBillingServiceIdentityVerifier, JwtBillingServiceIdentityVerifier>();
        services.AddScoped<BizConnect.BillingPayment.Application.Features.Payments.IPaymentStore, BizConnect.BillingPayment.Infrastructure.Persistence.Stores.PaymentStore>();
        services.AddScoped<BizConnect.BillingPayment.Application.Features.Payments.IPaymentConfigurationStore, BizConnect.BillingPayment.Infrastructure.Persistence.Stores.PaymentStore>();
        services.AddScoped<BizConnect.BillingPayment.Application.Features.Payments.IPaymentSettlementStore, BizConnect.BillingPayment.Infrastructure.Persistence.Stores.PaymentStore>();
        services.AddScoped<BizConnect.BillingPayment.Application.Features.Payments.IEventFeeCancellationStore, BizConnect.BillingPayment.Infrastructure.Persistence.Stores.PaymentStore>();
        services.AddScoped<BizConnect.BillingPayment.Application.Features.TenantLifecycle.ITenantLifecycleStore, BizConnect.BillingPayment.Infrastructure.Persistence.Stores.TenantLifecycleStore>();
        services.AddScoped<BizConnect.BillingPayment.Application.Features.EventFeeRefunds.IEventFeeRefundStore, BizConnect.BillingPayment.Infrastructure.Persistence.Stores.EventFeeRefundStore>();
        // SA selects the active payment channel.
        services.AddScoped<BizConnect.BillingPayment.Application.Features.Payments.IPayOsRuntime, BizConnect.BillingPayment.Infrastructure.External.PayOsRuntime>();
        services.AddScoped<BizConnect.BillingPayment.Application.Features.Payments.IPayOsSecretResolver, BizConnect.BillingPayment.Infrastructure.External.PayoutPayOsSecretResolver>();
        services.AddHttpClient<BizConnect.BillingPayment.Application.Features.Payments.IPayOsClient, BizConnect.BillingPayment.Infrastructure.External.PayOsClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.MaxResponseContentBufferSize = 65536;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RedactLoggedHeaders(["x-api-key"]);
        services.AddHttpClient<IPayOsAccountProbe, BizConnect.BillingPayment.Infrastructure.External.PayOsAccountProbe>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(20);
            client.MaxResponseContentBufferSize = 65536;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RedactLoggedHeaders(["x-api-key", "x-client-id"]);
        services.AddHttpClient<BizConnect.BillingPayment.Application.Features.Payments.IPaymentActivityGuard, BizConnect.BillingPayment.Infrastructure.External.PaymentActivityClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(5);
            client.MaxResponseContentBufferSize = 16384;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }).RemoveAllLoggers();
        services.AddHttpClient<BizConnect.BillingPayment.Application.Features.Payments.ITenantActivityGuard, BizConnect.BillingPayment.Infrastructure.External.PaymentActivityClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(5);
            client.MaxResponseContentBufferSize = 16384;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }).RemoveAllLoggers();
        services.AddHttpContextAccessor();
        services.AddHttpClient<IFinanceTenantLookup, PaymentActivityClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(5);
            client.MaxResponseContentBufferSize = 1048576;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }).RemoveAllLoggers();
        services.AddHttpClient<BizConnect.BillingPayment.Application.Features.Invoices.IFinanceCompanyLookup, PaymentActivityClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(5);
            client.MaxResponseContentBufferSize = 1048576;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }).RemoveAllLoggers();
        services.AddHttpClient<IBillingIdentityVerifier, IamBillingIdentityVerifier>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(5);
            client.MaxResponseContentBufferSize = 262144;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RedactLoggedHeaders(["Authorization"]);
        services.AddScoped<BizConnect.BillingPayment.Application.Features.FinancialLifecycle.IFinancialStore, BizConnect.BillingPayment.Infrastructure.Persistence.Stores.FinancialStore>();
        services.AddScoped<BizConnect.BillingPayment.Application.Features.FinancialLifecycle.IFinancialHistoryStore, BizConnect.BillingPayment.Infrastructure.Persistence.Stores.FinancialStore>();
        services.AddSingleton(Messaging.RabbitMqOptions.Read(configuration));
        services.AddSingleton<Messaging.RabbitMqConnection>();
        services.AddSingleton<BizConnect.BillingPayment.Application.IntegrationEvents.IEventTransport, Messaging.RabbitMqEventTransport>();
        services.AddSingleton<Messaging.RabbitMqInboxAdapter>();
        services.AddOwnedDatabase<BillingPaymentDbContext>(options => new BillingPaymentDbContext(options));
        services.AddHostedService<Messaging.RabbitMqInboxWorker>();
        services.AddScoped<BizConnect.BillingPayment.Application.Features.Payments.IPaymentSynchronizationQueue, BizConnect.BillingPayment.Infrastructure.Persistence.Stores.PaymentSynchronizationStore>();
        services.AddHostedService<BizConnect.BillingPayment.Infrastructure.Messaging.PaymentSynchronizationWorker>();
        services.AddHostedService<BizConnect.BillingPayment.Infrastructure.Messaging.AutomaticReceiptWorker>();
        services.AddScoped<BizConnect.BillingPayment.Application.IntegrationEvents.IOutboxStore, Messaging.OutboxStore>();
        services.AddScoped<BizConnect.BillingPayment.Application.IntegrationEvents.IInboxProcessor, Messaging.InboxProcessor>();
        services.AddHealthChecks().AddCheck<Messaging.DeliveryReadiness>("billing-readiness", tags: new[] { "readiness" });
        services.AddSingleton<Microsoft.Extensions.Hosting.IHostedService>(provider => new Messaging.BillingDeliveryWorker(provider.GetRequiredService<IServiceScopeFactory>(), configuration, provider.GetRequiredService<TimeProvider>(), provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<Messaging.BillingDeliveryWorker>>()));
        services.AddScoped<BizConnect.BillingPayment.Application.Features.Insights.IInsightsStore, BizConnect.BillingPayment.Infrastructure.Persistence.Stores.InsightsStore>();
        services.AddScoped<BizConnect.BillingPayment.Application.Features.Insights.IEngagementPaymentStore, BizConnect.BillingPayment.Infrastructure.Persistence.Stores.EngagementPaymentStore>();
        return services;
    }
}
