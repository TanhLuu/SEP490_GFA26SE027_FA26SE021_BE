using BizConnect.BillingPayment.Application.Behaviors;
using BizConnect.BillingPayment.Application.Common;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.BillingPayment.Application;
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));
        services.AddTransient(typeof(MediatR.IPipelineBehavior<, >), typeof(Behaviors.TenantActivityBehavior<, >));
        return services;
    }
}
