using MediatR;

using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.TenantStorage.Commands.EnsureTenantStorage;
public sealed class EnsureTenantStorageCommandHandler(ITenantStorageProvisioner storage) : IRequestHandler<EnsureTenantStorageCommand, TenantStorageResponse>
{
    public async Task<TenantStorageResponse> Handle(EnsureTenantStorageCommand request, CancellationToken ct)
    {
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
