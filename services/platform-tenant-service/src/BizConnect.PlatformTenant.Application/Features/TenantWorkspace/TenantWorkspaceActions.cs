using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
public sealed class TenantWorkspaceActions(ITenantWorkspaceStore store, ITenantOperationalGate gate, TimeProvider clock)
{
    public Task<(TenantBranding Branding, string? PreviousKey)> SetWorkspaceImageAsync(Guid tenantId, bool favicon, string? key, string? contentType, string? checksum, int? size, Guid actor, DateTimeOffset now, DateTimeOffset? expected, CancellationToken cancellationToken)
    {
        var actorId = actor;
        var expectedUpdatedAt = expected;
        return store.InLockAsync<(TenantBranding Branding, string? PreviousKey)>(tenantId, async () =>
        {
            await gate.EnsureAsync(tenantId, clock.GetUtcNow(), cancellationToken);
            var tenant = WorkspacePersistenceRules.Required(await store.ReadAsync(tenantId, true, cancellationToken), tenantId, true);
            var branding = tenant.Branding;
            if (expectedUpdatedAt is null || (branding is null ? expectedUpdatedAt != DateTimeOffset.MinValue : branding.UpdatedAt != expectedUpdatedAt.Value.ToUniversalTime()))
                throw new ConflictException("Nhận diện hiệp hội đã thay đổi. Vui lòng tải lại trước khi lưu.", "BRANDING_VERSION_CONFLICT");
            if (branding is null)
            {
                branding = TenantBrandingRules.Create(tenantId, null, null, null, null, now);
                store.Add(branding);
            }

            var previous = favicon ? branding.FaviconObjectKey : branding.LogoObjectKey;
            branding.SetImage(favicon, key, contentType, checksum, size, now);
            Record(tenantId, favicon ? "FAVICON" : "LOGO", previous, key, actorId, now);
            await store.SaveAsync(cancellationToken);
            return (branding, previous);
        }, cancellationToken);
    }

    private void Record(Guid tenantId, string field, string? oldValue, string? newValue, Guid actorId, DateTimeOffset at)
    {
        if (oldValue == newValue)
            return;
        if (WorkspacePersistenceRules.Change(tenantId, field, oldValue, newValue, actorId, at)is { } change)
            store.Add(change);
    }

    public Task<TenantBranding> SaveWorkspaceBrandingAsync(Guid tenantId, string? logo, string? favicon, string? primary, string? secondary, Guid actor, DateTimeOffset now, DateTimeOffset? expected, CancellationToken cancellationToken)
    {
        var logoObjectKey = logo;
        var faviconObjectKey = favicon;
        var primaryColor = primary;
        var secondaryColor = secondary;
        var actorId = actor;
        var updatedAt = now;
        var expectedUpdatedAt = expected;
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
                branding = TenantBrandingRules.Create(tenantId, logoObjectKey, faviconObjectKey, primaryColor, secondaryColor, updatedAt);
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

    public Task<TenantProfile> SaveWorkspaceDescriptionAsync(Guid tenantId, string? description, Guid actor, DateTimeOffset now, DateTimeOffset? expected, CancellationToken cancellationToken)
    {
        var actorId = actor;
        var updatedAt = now;
        var expectedUpdatedAt = expected;
        return store.InLockAsync<TenantProfile>(tenantId, async () =>
        {
            await gate.EnsureAsync(tenantId, clock.GetUtcNow(), cancellationToken);
            var tenant = WorkspacePersistenceRules.Required(await store.ReadAsync(tenantId, true, cancellationToken), tenantId, true);
            var profile = tenant.Profile ?? throw new NotFoundException($"TenantProfile for Tenant '{tenantId}' was not found.");
            if (expectedUpdatedAt is null || profile.UpdatedAt != expectedUpdatedAt.Value.ToUniversalTime())
                throw new ConflictException("Tenant profile changed; reload before saving.");
            // Identity and contact values change only through a platform-approved change request.
            var before = profile.Description;
            profile.UpdateDescription(description, updatedAt);
            Record(tenantId, "DESCRIPTION", before, profile.Description, actorId, updatedAt);
            await store.SaveAsync(cancellationToken);
            return profile;
        }, cancellationToken);
    }
}
