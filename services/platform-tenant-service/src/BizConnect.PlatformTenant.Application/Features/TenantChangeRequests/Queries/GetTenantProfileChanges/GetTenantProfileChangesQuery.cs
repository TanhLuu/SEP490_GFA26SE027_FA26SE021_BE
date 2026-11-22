using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantProfileChanges;
public sealed record GetTenantProfileChangesQuery(Guid tenantId, bool admin) : IRequest<IReadOnlyList<TenantProfileChangeView>>;
