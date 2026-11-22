using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.Tenants.Queries.GetTenant;
public sealed record GetTenantQuery(Guid TenantId) : IQuery<TenantDetailResponse>;
