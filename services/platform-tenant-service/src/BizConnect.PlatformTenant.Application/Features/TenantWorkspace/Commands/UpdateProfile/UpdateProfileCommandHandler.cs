using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.TenantWorkspace.TenantWorkspaceRules;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UpdateProfile;
public sealed class UpdateProfileCommandHandler(ITenantAccessAuthorizer accessAuthorizer, TimeProvider timeProvider, ITenantOperationalGate operationalGate, ICurrentAccount account, ISender usecases) : IRequestHandler<UpdateProfileCommand, TenantProfileResponse>
{
    public async Task<TenantProfileResponse> Handle(UpdateProfileCommand message, CancellationToken token)
    {
        Guid tenantId = message.TenantId;
        UpdateTenantProfileRequest request = message.Request;
        CancellationToken cancellationToken = token;
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.ProfileUpdate);
        await operationalGate.EnsureAsync(tenantId, timeProvider.GetUtcNow(), cancellationToken);
        var profile = await usecases.Send(new BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.SaveWorkspaceDescription.SaveWorkspaceDescriptionCommand(tenantId, request.Description, Actor, timeProvider.GetUtcNow(), request.ExpectedUpdatedAt), cancellationToken);
        return MapProfile(profile);
    }

    private Guid Actor => account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");
}
