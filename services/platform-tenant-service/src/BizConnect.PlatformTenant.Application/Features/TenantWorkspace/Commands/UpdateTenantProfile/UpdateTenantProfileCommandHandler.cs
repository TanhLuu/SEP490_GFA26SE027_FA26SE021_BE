using MediatR;

using static BizConnect.PlatformTenant.Application.Features.TenantWorkspace.TenantWorkspaceRules;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UpdateTenantProfile;
public sealed class UpdateTenantProfileCommandHandler(ITenantAccessAuthorizer accessAuthorizer, TimeProvider timeProvider, ITenantOperationalGate operationalGate, ICurrentAccount account, TenantWorkspaceActions tenantWorkspaceActions) : IRequestHandler<UpdateTenantProfileCommand, TenantProfileResponse>
{
    public async Task<TenantProfileResponse> Handle(UpdateTenantProfileCommand message, CancellationToken cancellationToken)
    {
        Guid tenantId = message.TenantId;
        UpdateTenantProfileRequest request = message.Request;
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.ProfileUpdate);
        await operationalGate.EnsureAsync(tenantId, timeProvider.GetUtcNow(), cancellationToken);
        var profile = await tenantWorkspaceActions.SaveWorkspaceDescriptionAsync(tenantId, request.Description, Actor, timeProvider.GetUtcNow(), request.ExpectedUpdatedAt, cancellationToken);
        return MapProfile(profile);
    }

    private Guid Actor => account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");
}
