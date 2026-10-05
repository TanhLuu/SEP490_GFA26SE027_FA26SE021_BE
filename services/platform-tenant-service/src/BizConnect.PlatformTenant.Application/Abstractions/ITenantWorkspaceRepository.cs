using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface ITenantWorkspaceRepository
{
    Task<TenantProfile?> GetProfileAsync(Guid tenantId, CancellationToken cancellationToken);

    Task<TenantProfile> UpdateProfileAsync(
        Guid tenantId,
        string displayName,
        string? shortName,
        string? description,
        string? websiteUrl,
        string? contactEmail,
        string? contactPhone,
        string? addressText,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken);

    Task<TenantBranding?> GetBrandingAsync(Guid tenantId, CancellationToken cancellationToken);

    Task<TenantBranding> UpsertBrandingAsync(
        Guid tenantId,
        string? logoObjectKey,
        string? faviconObjectKey,
        string? primaryColor,
        string? secondaryColor,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<TenantSetting>> GetSettingsAsync(
        Guid tenantId,
        CancellationToken cancellationToken);

    Task<TenantSetting> UpsertSettingAsync(
        Guid tenantId,
        string key,
        string value,
        TenantSettingValueType valueType,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken);
}
