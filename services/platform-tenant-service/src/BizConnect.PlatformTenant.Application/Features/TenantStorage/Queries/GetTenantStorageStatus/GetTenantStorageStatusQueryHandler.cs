using MediatR;

using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.TenantStorage.Queries.GetTenantStorageStatus;
public sealed class GetTenantStorageStatusQueryHandler(ITenantStorageProvisioner storage) : IRequestHandler<GetTenantStorageStatusQuery, TenantStorageResponse>
{
    public async Task<TenantStorageResponse> Handle(GetTenantStorageStatusQuery request, CancellationToken ct) => TenantStorageRules.View(request.TenantId, await storage.StatusAsync(request.TenantId, ct));
}
