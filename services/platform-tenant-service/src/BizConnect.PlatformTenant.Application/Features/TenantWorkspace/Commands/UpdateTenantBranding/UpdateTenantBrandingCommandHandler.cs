using MediatR;

using static BizConnect.PlatformTenant.Application.Features.TenantWorkspace.TenantWorkspaceRules;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UpdateTenantBranding;
public sealed class UpdateTenantBrandingCommandHandler(ITenantAccessAuthorizer accessAuthorizer, TimeProvider timeProvider, ITenantOperationalGate operationalGate, ICurrentAccount account, TenantWorkspaceActions tenantWorkspaceActions) : IRequestHandler<UpdateTenantBrandingCommand, TenantBrandingResponse>
{
    public async Task<TenantBrandingResponse> Handle(UpdateTenantBrandingCommand message, CancellationToken cancellationToken)
    {
        Guid tenantId = message.TenantId;
        UpdateTenantBrandingRequest request = message.Request;
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.BrandingUpdate);
        await operationalGate.EnsureAsync(tenantId, timeProvider.GetUtcNow(), cancellationToken);
        ValidateColor(request.PrimaryColor, nameof(request.PrimaryColor));
        ValidateColor(request.SecondaryColor, nameof(request.SecondaryColor));
        var branding = await tenantWorkspaceActions.SaveWorkspaceBrandingAsync(tenantId, null, null, request.PrimaryColor, request.SecondaryColor, Actor, timeProvider.GetUtcNow(), request.ExpectedUpdatedAt, cancellationToken);
        return MapBranding(branding);
    }

    private Guid Actor => account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");
}
