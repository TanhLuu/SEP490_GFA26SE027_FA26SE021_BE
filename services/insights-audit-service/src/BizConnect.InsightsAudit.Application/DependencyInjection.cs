using BizConnect.InsightsAudit.Application.Behaviors;
using Microsoft.Extensions.DependencyInjection;
namespace BizConnect.InsightsAudit.Application;
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(c=>c.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));
        services.AddTransient(typeof(MediatR.IPipelineBehavior<,>), typeof(InsightsPackageBehavior<,>));
        return services;
    }
}
