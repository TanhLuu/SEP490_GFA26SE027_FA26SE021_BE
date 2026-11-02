using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.TenantWorkspace.TenantWorkspaceRules;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetProfile;
public sealed class GetProfileQueryHandler(ITenantWorkspaceStore repository, ITenantAccessAuthorizer accessAuthorizer, TimeProvider timeProvider, ITenantOperationalGate operationalGate) : IRequestHandler<GetProfileQuery, TenantProfileResponse>
{
    public async Task<TenantProfileResponse> Handle(GetProfileQuery message, CancellationToken token)
    {
        Guid tenantId = message.TenantId;
        CancellationToken cancellationToken = token;
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.ProfileRead);
        await operationalGate.EnsureAsync(tenantId, timeProvider.GetUtcNow(), cancellationToken);
        var profile = WorkspacePersistenceRules.Required(await repository.ReadAsync(tenantId, false, cancellationToken), tenantId).Profile ?? throw new NotFoundException($"TenantProfile for Tenant '{tenantId}' was not found.");
        return MapProfile(profile);
    }
}
