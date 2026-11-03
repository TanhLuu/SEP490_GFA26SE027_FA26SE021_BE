using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantStorage.Commands.EnsureStorage;
public sealed class EnsureStorageCommandHandler(ITenantStorageProvisioner storage) : IRequestHandler<EnsureStorageCommand, TenantStorageResponse>
{
    public async Task<TenantStorageResponse> Handle(EnsureStorageCommand request, CancellationToken ct)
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
