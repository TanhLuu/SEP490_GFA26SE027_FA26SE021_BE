using BizConnect.BillingPayment.Application.Behaviors;
using BizConnect.BillingPayment.Application.Common;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.BillingPayment.Application;
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));
        services.AddScoped<Features.Payments.PaymentDestinationActions>();
        services.AddScoped<Features.Payments.PaymentSettlementActions>();
        services.AddScoped<Features.Payments.PaymentCheckoutActions>();
        services.AddScoped<Features.Payments.PaymentCancellationActions>();
        services.AddScoped<Features.ChargeRules.ChargeRuleActions>();
        services.AddScoped<Features.TenantPaymentConfigurations.TenantConfigurationActions>();
        services.AddScoped<Features.Invoices.InvoiceDetailActions>();
        services.AddTransient(typeof(MediatR.IPipelineBehavior<, >), typeof(Behaviors.TenantActivityBehavior<, >));
        return services;
    }
}
