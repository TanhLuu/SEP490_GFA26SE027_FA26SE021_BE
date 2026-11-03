using MediatR;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantProfileChanges;
public sealed class GetTenantProfileChangesQueryHandler(ITenantChangeRequestStore repository, ITenantAccessAuthorizer access, ICurrentAccount account) : IRequestHandler<GetTenantProfileChangesQuery, IReadOnlyList<TenantProfileChangeView>>
{
    public async Task<IReadOnlyList<TenantProfileChangeView>> Handle(GetTenantProfileChangesQuery message, CancellationToken ct)
    {
        Guid tenantId = message.tenantId;
        bool admin = message.admin;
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
