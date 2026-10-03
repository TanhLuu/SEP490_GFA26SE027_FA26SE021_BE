using BizConnect.PlatformTenant.Application;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Infrastructure;
using BizConnect.PlatformTenant.Infrastructure.Identity;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class DependencyInjectionTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(15)]
    [InlineData(3601)]
    public void OutboxLease_MustExceedIamDeadlineAndSafetyMargin(int seconds)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "unused-in-options-validation",
            ["IamGrpc:TimeoutSeconds"] = "10",
            ["TenantDefaults:Timezone"] = "Asia/Ho_Chi_Minh",
            ["TenantDefaults:Locale"] = "vi-VN",
            ["OutboxProcessor:LeaseSeconds"] = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture)
        }).Build();
        var exception = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddInfrastructure(configuration));
        Assert.Equal("IamGrpc and OutboxProcessor configuration is invalid.", exception.Message);
    }

    [Fact]
    public async Task AddInfrastructure_DefaultAccountVerifier_DoesNotClaimVerificationAvailable()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] =
                    "Host=localhost;Database=platform_tenant_db;Username=test;Password=test",
                ["TenantDefaults:Timezone"] = "Asia/Ho_Chi_Minh",
                ["TenantDefaults:Locale"] = "vi-VN"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddInfrastructure(configuration);
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var verifier = scope.ServiceProvider.GetRequiredService<IIamAccountService>();

        Assert.IsType<DeferredIamAccountService>(verifier);
        var result = await verifier.GetAccountStatusAsync(Guid.NewGuid(), CancellationToken.None);
        Assert.False(result.VerificationAvailable);
        Assert.False(result.IsVerified);
    }

    [Fact]
    public void AddApplication_PreservesExistingRegistrations()
    {
        IServiceCollection services = new ServiceCollection();
        var existing = ServiceDescriptor.Singleton(typeof(object), new object());
        services.Add(existing);

        var result = services.AddApplication();

        Assert.Same(services, result);
        Assert.Contains(existing, services);
        Assert.Contains(
            services,
            descriptor => descriptor.ServiceType == typeof(IPlatformCatalogService));
    }

    [Fact]
    public void AddInfrastructure_ResolvesPlatformTenantDbContext()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] =
                    "Host=localhost;Database=platform_tenant_db;Username=test;Password=test",
                ["TenantDefaults:Timezone"] = "Asia/Ho_Chi_Minh",
                ["TenantDefaults:Locale"] = "vi-VN"
            })
            .Build();
        var services = new ServiceCollection();

        services.AddInfrastructure(configuration);

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();

        Assert.Equal(
            "platform_tenant_db",
            dbContext.Database.GetDbConnection().Database);
    }
}

