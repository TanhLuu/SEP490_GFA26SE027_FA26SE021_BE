using BizConnect.PlatformTenant.Application.Common;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.Tenants.Queries.GetTenantNames;

public sealed class GetTenantNamesQueryHandler(ITenantStore store)
    : IRequestHandler<GetTenantNamesQuery, IReadOnlyList<TenantNameResponse>>
{
    public Task<IReadOnlyList<TenantNameResponse>> Handle(GetTenantNamesQuery request, CancellationToken ct)
    {
        if (request.TenantIds.Count is < 1 or > 100 || request.TenantIds.Contains(Guid.Empty))
            throw new ApplicationValidationException("Supply between 1 and 100 valid tenant IDs.");
        return store.GetNamesAsync(request.TenantIds.Distinct().ToArray(), ct);
    }
}
