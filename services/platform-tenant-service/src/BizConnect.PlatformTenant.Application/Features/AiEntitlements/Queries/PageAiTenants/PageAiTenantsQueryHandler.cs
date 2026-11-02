using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantFeatures;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantQuotas;
using BizConnect.PlatformTenant.Domain.Entities;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiEntitlements.Queries.PageAiTenants;
public sealed class PageAiTenantsQueryHandler(IAiEntitlementStore store) : IRequestHandler<PageAiTenantsQuery, IReadOnlyList<Guid>>
{
    public Task<IReadOnlyList<Guid>> Handle(PageAiTenantsQuery r, CancellationToken ct)
    {
        if (r.Size is < 1 or > 200)
            throw new ArgumentException("Invalid page size.");
        return store.PageAsync(r.After, r.Size, ct);
    }
}
