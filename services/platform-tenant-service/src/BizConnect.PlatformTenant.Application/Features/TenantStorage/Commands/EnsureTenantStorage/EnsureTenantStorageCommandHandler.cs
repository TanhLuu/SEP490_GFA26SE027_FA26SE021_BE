using MediatR;

using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantStorage.Commands.EnsureTenantStorage;
public sealed class EnsureTenantStorageCommandHandler(ITenantStorageProvisioner storage, ITenantActivationStore tenants) : IRequestHandler<EnsureTenantStorageCommand, TenantStorageResponse>
{
    public async Task<TenantStorageResponse> Handle(EnsureTenantStorageCommand request, CancellationToken ct)
    {
        var tenant = await tenants.TenantAsync(request.TenantId, false, ct)
            ?? throw new NotFoundException($"Tenant '{request.TenantId}' was not found.");
        TenantStorageRules.EnsureCanProvision(tenant);
        try
        {
            await storage.EnsureReadyAsync(request.TenantId, ct);
        }
        catch (HttpRequestException)
        {
        } // The per-service states below say which one is not ready.

        return TenantStorageRules.View(request.TenantId, await storage.StatusAsync(request.TenantId, ct));
    }
}
