using BizConnect.Storage;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeStatuses;
using static BizConnect.PlatformTenant.Domain.Enums.TenantChangeRequestStatus;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeRequestRules;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.TenantChangeRequestProfileChanges;
public sealed class TenantChangeRequestProfileChangesQueryHandler(ITenantChangeRequestStore repository, ITenantAccessAuthorizer access, ICurrentAccount account) : IRequestHandler<TenantChangeRequestProfileChangesQuery, IReadOnlyList<TenantProfileChangeView>>
{
    public async Task<IReadOnlyList<TenantProfileChangeView>> Handle(TenantChangeRequestProfileChangesQuery message, CancellationToken token)
    {
        Guid tenantId = message.tenantId;
        bool admin = message.admin;
        CancellationToken ct = token;
        if (admin)
            Platform();
        else
            Association(tenantId, write: false);
        return (await repository.ProfileChangesAsync(tenantId, ct)).Take(200).Select(x => new TenantProfileChangeView(x.ChangeId, x.Field, x.OldValue, x.NewValue, x.Source, x.RequestId, x.ChangedAt)).ToArray();
    }

    private void Association(Guid tenantId, bool write)
    {
        if (account.IsSuperAdmin)
            throw new ForbiddenException("Use the platform workspace.");
        access.EnsureTenantAccess(tenantId, write ? TenantPermissions.ProfileUpdate : TenantPermissions.ProfileRead);
    }

    private void Platform()
    {
        if (!account.IsSuperAdmin)
            throw new ForbiddenException("Super Admin is required.");
    }
}
