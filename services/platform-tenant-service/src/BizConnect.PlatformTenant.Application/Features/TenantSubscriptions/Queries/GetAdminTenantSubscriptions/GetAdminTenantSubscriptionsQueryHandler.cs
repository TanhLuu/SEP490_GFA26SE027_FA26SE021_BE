using MediatR;
using BizConnect.PlatformTenant.Domain.Enums;

using static BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.SubscriptionRules;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetAdminTenantSubscriptions;
public sealed class GetAdminTenantSubscriptionsQueryHandler(ISubscriptionReadStore reads, ITenantAccessAuthorizer authorizer, TimeProvider clock, TenantSubscriptionsActions tenantSubscriptionsActions) : IRequestHandler<GetAdminTenantSubscriptionsQuery, PagedResponse<SubscriptionResponse>>
{
    public async Task<PagedResponse<SubscriptionResponse>> Handle(GetAdminTenantSubscriptionsQuery r, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(r.TenantId, TenantPermissions.SubscriptionRead);
        if (r.Page < 1 || r.PageSize is < 1 or > 100)
            throw new ApplicationValidationException("Page >= 1 and pageSize between 1 and 100 are required.");
        var now = clock.GetUtcNow();
        if (!await reads.ExistsAsync(r.TenantId, ct))
            throw new NotFoundException("Tenant was not found.");
        var data = await reads.PageAsync(r.TenantId, r.Page, r.PageSize, ct);
        var immediate = await ReadInstructionsAsync(data.Items.Where(s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT).Select(s => s.SubscriptionId).ToArray(), ct);
        return new(data.Items.Select(s => Map(s, now, immediate.Contains(s.SubscriptionId))).ToArray(), r.Page, r.PageSize, data.Count, (int)Math.Ceiling(data.Count / (double)r.PageSize));
    }

    private Task<HashSet<Guid>> ReadInstructionsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => tenantSubscriptionsActions.GetImmediateChangeInstructionsAsync(ids, ct);
}
