using BizConnect.B2BNetworking.Application;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class DependencyInjectionTests
{
    [Fact]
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

