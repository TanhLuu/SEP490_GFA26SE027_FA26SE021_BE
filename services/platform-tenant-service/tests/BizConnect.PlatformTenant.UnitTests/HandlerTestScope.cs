using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.PlatformTenant.UnitTests;
// Test-only composition: every Send resolves the production handler against the supplied in-memory ports.
internal sealed class HandlerTestScope
{
    private readonly ServiceProvider provider;
    public HandlerTestScope(params object? [] dependencies)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMediatR(c => c.RegisterServicesFromAssembly(typeof(BizConnect.PlatformTenant.Application.DependencyInjection).Assembly));
        foreach (var dependency in dependencies)
        {
            if (dependency is null)
                continue;
            services.AddSingleton(dependency.GetType(), dependency);
            if (dependency is TimeProvider clock)
                services.AddSingleton(clock);
            foreach (var contract in dependency.GetType().GetInterfaces())
                services.AddSingleton(contract, dependency);
        }

        provider = services.BuildServiceProvider();
    }

    public T Create<T>()
        where T : class => ActivatorUtilities.CreateInstance<T>(provider);
}
