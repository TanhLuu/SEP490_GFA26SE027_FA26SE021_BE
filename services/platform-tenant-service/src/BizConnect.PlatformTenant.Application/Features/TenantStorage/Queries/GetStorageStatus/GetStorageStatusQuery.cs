using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantStorage.Queries.GetStorageStatus;
public sealed record GetStorageStatusQuery(Guid TenantId) : IRequest<TenantStorageResponse>;
