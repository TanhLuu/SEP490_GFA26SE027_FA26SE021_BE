using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BizConnect.CommunityEvent.Application;
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<Common.InactiveAssociationAccess>();
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));
        services.AddTransient(typeof(MediatR.IPipelineBehavior<, >), typeof(Behaviors.PackageAccessBehavior<, >));
        services.AddTransient(typeof(MediatR.IPipelineBehavior<, >), typeof(Behaviors.AdminActivityBehavior<, >));
        return services;
    }
}
