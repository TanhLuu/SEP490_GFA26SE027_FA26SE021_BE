using Microsoft.Extensions.DependencyInjection;
namespace BizConnect.InsightsAudit.Application;
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(c=>c.RegisterServicesFromAssemblyContaining<ReportingService>());
        services.AddTransient(typeof(MediatR.IPipelineBehavior<,>), typeof(InsightsPackageBehavior<,>));
        return services;
    }
}
