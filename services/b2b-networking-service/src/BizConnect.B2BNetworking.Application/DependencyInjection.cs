using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.B2BNetworking.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(options => options.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));
        services.AddScoped<BusinessNeeds.BusinessNeedMutations>();
        return services;
    }
}

