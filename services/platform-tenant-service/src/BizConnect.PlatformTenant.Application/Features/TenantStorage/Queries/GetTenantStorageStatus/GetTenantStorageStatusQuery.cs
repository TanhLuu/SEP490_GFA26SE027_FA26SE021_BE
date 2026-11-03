using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantStorage.Queries.GetTenantStorageStatus;
public sealed record GetTenantStorageStatusQuery(Guid TenantId) : IRequest<TenantStorageResponse>;
