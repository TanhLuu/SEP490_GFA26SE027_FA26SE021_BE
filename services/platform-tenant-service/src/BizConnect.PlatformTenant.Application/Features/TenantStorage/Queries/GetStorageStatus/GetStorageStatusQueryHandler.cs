using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantStorage.Queries.GetStorageStatus;
public sealed class GetStorageStatusQueryHandler(ITenantStorageProvisioner storage) : IRequestHandler<GetStorageStatusQuery, TenantStorageResponse>
{
    public async Task<TenantStorageResponse> Handle(GetStorageStatusQuery request, CancellationToken ct) => TenantStorageRules.View(request.TenantId, await storage.StatusAsync(request.TenantId, ct));
}
