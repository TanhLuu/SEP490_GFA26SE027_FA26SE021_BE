using BizConnect.BillingPayment.Application;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class DependencyInjectionTests
{
    /* Named assertion step retained by RiskWorkflows.cs. */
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

