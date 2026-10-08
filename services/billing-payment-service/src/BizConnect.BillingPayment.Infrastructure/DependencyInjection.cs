using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Infrastructure.Invoices;
using BizConnect.BillingPayment.Infrastructure.Configuration;
using BizConnect.BillingPayment.Infrastructure.Identity;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.BillingPayment.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services,IConfiguration configuration)
    {
        var connectionString=configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        services.AddDbContext<BillingPaymentDbContext>(options=>options.UseNpgsql(connectionString));
        services.AddScoped<IBillingConfigurationStore,BillingConfigurationStore>();
        services.AddScoped<IDevelopmentDataSeeder,DevelopmentDataSeeder>();
        services.AddScoped<IInvoiceStore,InvoiceStore>();
        services.AddSingleton<IBillingServiceIdentityVerifier,JwtBillingServiceIdentityVerifier>();
        services.AddScoped<BizConnect.BillingPayment.Application.Payments.IPaymentStore,BizConnect.BillingPayment.Infrastructure.Payments.PaymentStore>();
        services.AddSingleton<BizConnect.BillingPayment.Application.Payments.IMoMoRuntime,BizConnect.BillingPayment.Infrastructure.Payments.MoMoRuntime>();
        services.AddSingleton<BizConnect.BillingPayment.Application.Payments.IMoMoSecretResolver,BizConnect.BillingPayment.Infrastructure.Payments.ConfigurationMoMoSecretResolver>();
        services.AddHttpClient<BizConnect.BillingPayment.Application.Payments.IMoMoPaymentClient,BizConnect.BillingPayment.Infrastructure.Payments.MoMoPaymentClient>(client =>
        { client.Timeout = TimeSpan.FromSeconds(30); client.MaxResponseContentBufferSize = 65536; })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddHttpContextAccessor();
        services.AddHttpClient<IBillingIdentityVerifier, IamBillingIdentityVerifier>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(5);
            client.MaxResponseContentBufferSize = 262144;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
          .RedactLoggedHeaders(["Authorization"]);
        services.AddSingleton<IMoMoConfigurationSource,MoMoConfigurationSource>();
        services.AddScoped<BizConnect.BillingPayment.Application.Finance.IFinancialStore,BizConnect.BillingPayment.Infrastructure.Finance.FinancialStore>();
        services.AddSingleton(Delivery.RabbitMqOptions.Read(configuration));
        services.AddSingleton<Delivery.RabbitMqConnection>();
        services.AddSingleton<BizConnect.BillingPayment.Application.Delivery.IEventTransport, Delivery.RabbitMqEventTransport>();
        services.AddSingleton<Delivery.RabbitMqInboxAdapter>();
        services.AddHostedService<Delivery.RabbitMqInboxWorker>();
        services.AddScoped<BizConnect.BillingPayment.Application.Delivery.IOutboxStore, Delivery.OutboxStore>();
        services.AddScoped<BizConnect.BillingPayment.Application.Delivery.OutboxPublisher>();
        services.AddScoped<BizConnect.BillingPayment.Application.Delivery.IInboxProcessor, Delivery.InboxProcessor>();
        services.AddScoped<BizConnect.BillingPayment.Application.Delivery.IReminderProcessor, Delivery.ReminderProcessor>();
        services.AddScoped<BizConnect.BillingPayment.Application.Delivery.IEventRecovery, Delivery.EventRecovery>();
        services.AddScoped<BizConnect.BillingPayment.Application.Delivery.IScheduledReconciliation>(provider =>
            provider.GetRequiredService<BizConnect.BillingPayment.Application.Finance.ReconciliationService>());
        services.AddScoped<BizConnect.BillingPayment.Application.Delivery.IReconciliationScheduler, Delivery.ReconciliationScheduler>();
        services.AddHealthChecks().AddCheck<Delivery.DeliveryReadiness>("billing-readiness", tags: new[] { "readiness" });
        foreach (var lane in new[] { "Outbox", "Reminder", "Reconciliation" })
            services.AddSingleton<Microsoft.Extensions.Hosting.IHostedService>(provider => new Delivery.BillingDeliveryWorker(lane,
                provider.GetRequiredService<IServiceScopeFactory>(), configuration, provider.GetRequiredService<TimeProvider>(),
                provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<Delivery.BillingDeliveryWorker>>()));
        services.AddScoped<BizConnect.BillingPayment.Application.Insights.IInsightsReader,Persistence.InsightsReader>();
        return services;
    }
}