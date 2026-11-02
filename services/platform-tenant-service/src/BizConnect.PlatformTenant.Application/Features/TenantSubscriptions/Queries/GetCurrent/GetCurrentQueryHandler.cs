using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.TenantUsage;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.SubscriptionRules;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetCurrent;
public sealed class GetCurrentQueryHandler(ISubscriptionReadStore reads, ITenantAccessAuthorizer authorizer, TimeProvider clock) : IRequestHandler<GetCurrentQuery, SubscriptionResponse>
{
    public async Task<SubscriptionResponse> Handle(GetCurrentQuery r, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(r.TenantId, TenantPermissions.SubscriptionRead);
        var now = clock.GetUtcNow();
        if (!await reads.ExistsAsync(r.TenantId, ct))
            throw new NotFoundException("Tenant was not found.");
        var terms = await reads.ActiveAsync(r.TenantId, ct);
        return Map(CurrentSubscriptionResolver.Resolve(terms, now) ?? throw new NotFoundException("Tenant has no current effective subscription."), now);
    }
}
