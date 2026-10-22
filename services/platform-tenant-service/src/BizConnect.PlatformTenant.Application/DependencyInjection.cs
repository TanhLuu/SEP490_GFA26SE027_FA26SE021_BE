using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Application.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BizConnect.PlatformTenant.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<AiAdministration.AiAdministrationService>();
        services.AddScoped<IPlatformCatalogService, PlatformCatalogService>();
        services.AddScoped<IAssociationRegistrationService, AssociationRegistrationService>();
        services.AddScoped<ITenantOnboardingService, TenantOnboardingService>();
        services.AddScoped<SubscriptionService>();
        services.AddScoped<ISubscriptionTermTransitionService>(provider => provider.GetRequiredService<SubscriptionService>());
        services.AddScoped<IPlatformSubscriptionPaymentHandler, PlatformSubscriptionPaymentHandler>();
        services.AddScoped<ITenantProvisioningService, TenantProvisioningService>();
        services.TryAddScoped<ITenantStorageProvisioner, SharedTenantStorage>();
        services.AddScoped<ITenantAccessAuthorizer, TenantAccessAuthorizer>();
        services.AddScoped<ITenantWorkspaceService, TenantWorkspaceService>();
        services.AddScoped<TenantOperationsService>();
        services.AddScoped<ITenantOperationsService>(provider => provider.GetRequiredService<TenantOperationsService>());
        services.AddScoped<ITenantUsageRecorder>(provider => provider.GetRequiredService<TenantOperationsService>());
        services.AddScoped<SupportService>();
        services.AddScoped<SupportConversationService>();
        services.AddScoped<CompanySupportService>();
        services.AddScoped<AssociationSupportService>();
        services.AddScoped<ISupportService>(provider => provider.GetRequiredService<SupportService>());
        services.AddScoped<ISupportAccessService>(provider => provider.GetRequiredService<SupportService>());
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));
        return services;
    }
}

