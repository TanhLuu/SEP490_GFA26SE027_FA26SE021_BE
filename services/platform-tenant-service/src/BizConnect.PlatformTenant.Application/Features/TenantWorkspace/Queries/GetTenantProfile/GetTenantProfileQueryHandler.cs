using MediatR;

using static BizConnect.PlatformTenant.Application.Features.TenantWorkspace.TenantWorkspaceRules;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetTenantProfile;
public sealed class GetTenantProfileQueryHandler(ITenantWorkspaceStore repository, ITenantAccessAuthorizer accessAuthorizer, TimeProvider timeProvider, ITenantOperationalGate operationalGate) : IRequestHandler<GetTenantProfileQuery, TenantProfileResponse>
{
    public async Task<TenantProfileResponse> Handle(GetTenantProfileQuery message, CancellationToken cancellationToken)
    {
        Guid tenantId = message.TenantId;
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.ProfileRead);
        await operationalGate.EnsureReadableAsync(tenantId, timeProvider.GetUtcNow(), cancellationToken);
        var profile = WorkspacePersistenceRules.Required(await repository.ReadAsync(tenantId, false, cancellationToken), tenantId).Profile ?? throw new NotFoundException($"TenantProfile for Tenant '{tenantId}' was not found.");
        return MapProfile(profile);
    }
}
