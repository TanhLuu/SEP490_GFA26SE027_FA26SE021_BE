using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.Tenants.Queries.GetTenantNames;

public sealed record GetTenantNamesQuery(IReadOnlyList<Guid> TenantIds) : IQuery<IReadOnlyList<TenantNameResponse>>;
