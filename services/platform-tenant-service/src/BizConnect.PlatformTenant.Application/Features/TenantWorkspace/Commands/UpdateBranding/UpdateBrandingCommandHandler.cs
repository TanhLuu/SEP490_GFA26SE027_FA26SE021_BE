using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.TenantWorkspace.TenantWorkspaceRules;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UpdateBranding;
public sealed class UpdateBrandingCommandHandler(ITenantAccessAuthorizer accessAuthorizer, TimeProvider timeProvider, ITenantOperationalGate operationalGate, ICurrentAccount account, ISender usecases) : IRequestHandler<UpdateBrandingCommand, TenantBrandingResponse>
{
    public async Task<TenantBrandingResponse> Handle(UpdateBrandingCommand message, CancellationToken token)
    {
        Guid tenantId = message.TenantId;
        UpdateTenantBrandingRequest request = message.Request;
        CancellationToken cancellationToken = token;
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.BrandingUpdate);
        await operationalGate.EnsureAsync(tenantId, timeProvider.GetUtcNow(), cancellationToken);
        ValidateColor(request.PrimaryColor, nameof(request.PrimaryColor));
        ValidateColor(request.SecondaryColor, nameof(request.SecondaryColor));
        var branding = await usecases.Send(new BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.SaveWorkspaceBranding.SaveWorkspaceBrandingCommand(tenantId, null, null, request.PrimaryColor, request.SecondaryColor, Actor, timeProvider.GetUtcNow(), request.ExpectedUpdatedAt), cancellationToken);
        return MapBranding(branding);
    }

    private Guid Actor => account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");
}
