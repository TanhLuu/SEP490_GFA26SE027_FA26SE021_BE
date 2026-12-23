using BizConnect.PlatformTenant.Application.Features.SubscriptionInvoices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.AiEntitlements;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;

namespace BizConnect.PlatformTenant.Application;
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<Features.AiAdministration.Queries.GetAiTenantUsage.AiTenantUsagePageCache>();
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));
        services.AddTransient(typeof(MediatR.IPipelineBehavior<,>), typeof(Behaviors.AdminActivityBehavior<,>));
        services.AddScoped<ISubscriptionInvoiceSynchronization, SubscriptionInvoiceSynchronization>();
        services.AddScoped<PlatformCatalogActions>();
        services.AddScoped<TenantSubscriptionsActions>();
        services.AddScoped<AiEntitlementsActions>();
        services.AddScoped<TenantOperationsActions>();
        services.AddScoped<TenantClosingCheck>();
        services.AddScoped<SupportRequestsActions>();
        services.AddScoped<TenantProvisioningActions>();
        services.AddSingleton<ProvisioningRetries>();
        services.AddScoped<IntegrationEventsActions>();
        services.AddScoped<TenantWorkspaceActions>();
        services.AddScoped<AiAdministrationActions>();
        return services;
    }
}
