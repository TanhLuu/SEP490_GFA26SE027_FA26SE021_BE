using MediatR;
using BizConnect.PlatformTenant.Domain.Rules;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites.Commands.SaveTenantLanding;
public sealed class SaveTenantLandingCommandHandler(ITenantAccessAuthorizer authorizer, TimeProvider clock, ITenantOperationalGate gate, ITenantSiteWriteStore writes) : IRequestHandler<SaveTenantLandingCommand, LandingSettingsView>
{
    public async Task<LandingSettingsView> Handle(SaveTenantLandingCommand message, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(message.TenantId, TenantPermissions.BrandingUpdate);
        var tenantId = message.TenantId;
        var request = message.Request;
        var now = clock.GetUtcNow();
        await gate.EnsureAsync(tenantId, now, ct);
        if (await writes.TenantAsync(tenantId, ct)is null)
            throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        var settings = await writes.LandingAsync(tenantId, ct);
        // First save starts the association's own settings; afterwards the caller must hold the current version.
        if (settings is null)
        {
            if (request.ExpectedVersion is not null)
                throw new ConflictException("Cài đặt trang giới thiệu vừa thay đổi. Hãy tải lại rồi thử lại.");
            settings = TenantLandingSettingsRules.Create(tenantId);
            writes.Add(settings);
        }
        else if (request.ExpectedVersion != settings.Version)
            throw new ConflictException("Cài đặt trang giới thiệu vừa thay đổi. Hãy tải lại rồi thử lại.");
        settings.Change(request.Tagline, request.ShowMemberCount, request.ShowPackages, request.ShowEvents, request.ShowNews, request.ShowFeaturedMembers, now);
        await writes.SaveLandingAsync(ct);
        return new(settings.Tagline, settings.ShowMemberCount, settings.ShowPackages, settings.ShowEvents, settings.ShowNews, settings.ShowFeaturedMembers, settings.Version, false);
    }
}
