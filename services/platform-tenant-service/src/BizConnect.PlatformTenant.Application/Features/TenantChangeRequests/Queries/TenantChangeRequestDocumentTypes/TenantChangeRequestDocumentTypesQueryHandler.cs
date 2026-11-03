using BizConnect.Storage;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeStatuses;
using static BizConnect.PlatformTenant.Domain.Enums.TenantChangeRequestStatus;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeRequestRules;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.TenantChangeRequestDocumentTypes;
public sealed class TenantChangeRequestDocumentTypesQueryHandler(ITenantChangeRequestStore repository, ITenantAccessAuthorizer access, ICurrentAccount account, IAssociationDocumentCatalog catalog) : IRequestHandler<TenantChangeRequestDocumentTypesQuery, IReadOnlyList<AssociationDocumentType>>
{
    public async Task<IReadOnlyList<AssociationDocumentType>> Handle(TenantChangeRequestDocumentTypesQuery message, CancellationToken token)
    {
        Guid tenantId = message.tenantId;
        CancellationToken ct = token;
        Association(tenantId, write: false);
        return await catalog.ListAsync(ct);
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

    private void Association(Guid tenantId, bool write)
    {
        if (account.IsSuperAdmin)
            throw new ForbiddenException("Use the platform workspace.");
        access.EnsureTenantAccess(tenantId, write ? TenantPermissions.ProfileUpdate : TenantPermissions.ProfileRead);
    }
}
