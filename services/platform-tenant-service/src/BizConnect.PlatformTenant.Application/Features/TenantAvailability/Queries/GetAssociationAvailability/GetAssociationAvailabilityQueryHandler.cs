using MediatR;

using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantAvailability.Queries.GetAssociationAvailability;
public sealed class GetAssociationAvailabilityQueryHandler(ITenantAvailabilityStore store, ICurrentAccount current) : IRequestHandler<GetAssociationAvailabilityQuery, AssociationAvailabilityView?>
{
    public async Task<AssociationAvailabilityView?> Handle(GetAssociationAvailabilityQuery request, CancellationToken ct)
    {
        var tenant = await store.TenantAsync(request.TenantId, ct);
        if (tenant is null)
            return null;
        var change = await store.LastChangeAsync(request.TenantId, tenant.Status, ct);
        // Only the association's verified staff/administrator and SA may see an administrative reason.
        var reason = current.IsSuperAdmin || current.TenantId == request.TenantId ? change?.Reason : null;
        return new(request.TenantId, tenant.Status.ToString(), reason, change?.ChangedAt, tenant.Version);
    }
}
