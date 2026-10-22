using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.BillingPayment.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<BillingActor>();
        services.AddScoped<IBillingActor>(provider=>provider.GetRequiredService<BillingActor>());
        services.AddScoped<BillingConfigurationService>();
        services.AddScoped<BillingServiceActor>();
        services.AddScoped<InvoiceService>();
        services.AddScoped<EventFeeInvoiceService>();
        services.AddScoped<MembershipFeePolicyService>();
        services.AddScoped<BizConnect.BillingPayment.Application.Payments.PaymentService>();
        services.AddScoped<BizConnect.BillingPayment.Application.Finance.ReceiptService>();
        services.AddScoped<BizConnect.BillingPayment.Application.Finance.FinancialHistoryService>();
        services.AddScoped<BizConnect.BillingPayment.Application.Finance.PaymentAdministrationService>();
        services.AddScoped<BizConnect.BillingPayment.Application.Finance.AssociationPaymentReconciliation>();
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));
        services.AddTransient(typeof(MediatR.IPipelineBehavior<,>), typeof(Payments.TenantActivityBehavior<,>));
        return services;
    }
}
