using BizConnect.Storage;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeStatuses;
using static BizConnect.PlatformTenant.Domain.Enums.TenantChangeRequestStatus;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeRequestRules;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.TenantChangeRequestQueue;
public sealed class TenantChangeRequestQueueQueryHandler(ITenantChangeRequestStore repository, ITenantAccessAuthorizer access, ICurrentAccount account) : IRequestHandler<TenantChangeRequestQueueQuery, IReadOnlyList<TenantChangeRequestView>>
{
    public async Task<IReadOnlyList<TenantChangeRequestView>> Handle(TenantChangeRequestQueueQuery message, CancellationToken token)
    {
        Guid? tenantId = message.tenantId;
        string? status = message.status;
        CancellationToken ct = token;
        Platform();
        TenantChangeRequestStatus? filter = null;
        if (status is not null)
        {
            if (!Enum.TryParse<TenantChangeRequestStatus>(status, out var parsed) || !Enum.IsDefined(parsed) || status != parsed.ToString())
                throw new ApplicationValidationException("Unknown change request status.", "INVALID_STATUS");
            filter = parsed;
        }

        // The platform queue shows submitted requests; one association's view shows its whole history.
        var requests = (await repository.ListAsync(tenantId, filter ?? (tenantId is null ? SUBMITTED : null), ct)).Take(100).ToArray();
        var names = await repository.TenantNamesAsync(requests.Select(x => x.TenantId).Distinct().ToArray(), ct);
        var views = new List<TenantChangeRequestView>(requests.Length);
        foreach (var request in requests)
            views.Add(new(request, await repository.CurrentAsync(request.TenantId, tenant => TenantChangeReadRules.Current(request.TenantId, tenant), ct), await repository.AttachmentsAsync(request, ct), names.GetValueOrDefault(request.TenantId)));
        return views;
    }

    // ---------- Association ----------
    private async Task<IReadOnlyList<TenantChangeRequestView>> ListAsync(Guid tenantId, CancellationToken ct)
    {
        Association(tenantId, write: false);
        var current = await repository.CurrentAsync(tenantId, tenant => TenantChangeReadRules.Current(tenantId, tenant), ct);
        var views = new List<TenantChangeRequestView>();
        foreach (var request in (await repository.ListAsync(tenantId, null, ct)).Take(50))
            views.Add(new(request, current, await repository.AttachmentsAsync(request, ct)));
        return views;
    }

    private void Platform()
    {
        if (!account.IsSuperAdmin)
            throw new ForbiddenException("Super Admin is required.");
    }

    private void Association(Guid tenantId, bool write)
    {
        if (account.IsSuperAdmin)
            throw new ForbiddenException("Use the platform workspace.");
        access.EnsureTenantAccess(tenantId, write ? TenantPermissions.ProfileUpdate : TenantPermissions.ProfileRead);
    }
}
