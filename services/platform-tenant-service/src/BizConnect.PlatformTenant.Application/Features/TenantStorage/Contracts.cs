using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.TenantStorage;
public sealed record TenantStorageResponse(Guid TenantId, bool Ready, IReadOnlyList<TenantStorageServiceStatus> Services);
