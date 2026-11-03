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

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetAll;
public sealed class GetAllQueryHandler(ISubscriptionReadStore reads, ISender mediator, ITenantAccessAuthorizer authorizer, TimeProvider clock) : IRequestHandler<GetAllQuery, PagedResponse<SubscriptionResponse>>
{
    public async Task<PagedResponse<SubscriptionResponse>> Handle(GetAllQuery r, CancellationToken ct)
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

    private Task<HashSet<Guid>> ReadInstructionsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => mediator.Send(new BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.ReadImmediateInstructions.ReadImmediateInstructionsQuery(ids), ct);
}
