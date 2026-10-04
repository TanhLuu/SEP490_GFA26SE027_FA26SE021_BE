using BizConnect.CompanyMembership.Application;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class DependencyInjectionTests
{
    // Assertion step composed by a named risk workflow; not independently discovered.
    public void AddApplication_PreservesExistingRegistrations()
    {
        IServiceCollection services = new ServiceCollection();
        var existing = ServiceDescriptor.Singleton(typeof(object), new object());
        services.Add(existing);

        var result = services.AddApplication();

        Assert.Same(services, result);
        Assert.Contains(existing, services);
    }
}

