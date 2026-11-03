using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.SaveWorkspaceBranding;
public sealed class SaveWorkspaceBrandingCommandHandler(ITenantWorkspaceStore store, ITenantOperationalGate gate, TimeProvider clock) : IRequestHandler<SaveWorkspaceBrandingCommand, TenantBranding>
{
    public Task<TenantBranding> Handle(SaveWorkspaceBrandingCommand r, CancellationToken cancellationToken)
    {
        var tenantId = r.TenantId;
        var logoObjectKey = r.Logo;
        var faviconObjectKey = r.Favicon;
        var primaryColor = r.Primary;
        var secondaryColor = r.Secondary;
        var actorId = r.Actor;
        var updatedAt = r.Now;
        var expectedUpdatedAt = r.Expected;
        return store.InLockAsync<TenantBranding>(tenantId, async () =>
        {
            await gate.EnsureAsync(tenantId, clock.GetUtcNow(), cancellationToken);
            var tenant = WorkspacePersistenceRules.Required(await store.ReadAsync(tenantId, true, cancellationToken), tenantId, true);
            var branding = tenant.Branding;
            var before = (branding?.LogoObjectKey, branding?.FaviconObjectKey, branding?.PrimaryColor, branding?.SecondaryColor);
            // Legacy clients may still send keys (including null); only the image commands change them.
            logoObjectKey = before.Item1;
            faviconObjectKey = before.Item2;
            if (expectedUpdatedAt is null || (branding is null ? expectedUpdatedAt != DateTimeOffset.MinValue : branding.UpdatedAt != expectedUpdatedAt.Value.ToUniversalTime()))
                throw new ConflictException("Tenant branding changed; reload before saving.");
            if (branding is null)
            {
                branding = TenantBranding.Create(tenantId, logoObjectKey, faviconObjectKey, primaryColor, secondaryColor, updatedAt);
                store.Add(branding);
            }
            else
            {
                branding.Update(logoObjectKey, faviconObjectKey, primaryColor, secondaryColor, updatedAt);
            }

            // Branding is free to change but every change is recorded.
            Record(tenantId, "LOGO", before.Item1, branding.LogoObjectKey, actorId, updatedAt);
            Record(tenantId, "FAVICON", before.Item2, branding.FaviconObjectKey, actorId, updatedAt);
            Record(tenantId, "PRIMARY_COLOR", before.Item3, branding.PrimaryColor, actorId, updatedAt);
            Record(tenantId, "SECONDARY_COLOR", before.Item4, branding.SecondaryColor, actorId, updatedAt);
            await store.SaveAsync(cancellationToken);
            return branding;
        }, cancellationToken);
    }

    private void Record(Guid tenantId, string field, string? oldValue, string? newValue, Guid actorId, DateTimeOffset at)
    {
        if (oldValue == newValue)
            return;
        if (WorkspacePersistenceRules.Change(tenantId, field, oldValue, newValue, actorId, at)is { } change)
            store.Add(change);
    }
}
