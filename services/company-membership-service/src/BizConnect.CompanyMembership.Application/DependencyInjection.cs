using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.CompanyMembership.Application;
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));
        services.AddTransient(typeof(MediatR.IPipelineBehavior<, >), typeof(Behaviors.TenantOperationalBehavior<, >));
        return services;
    }
}
