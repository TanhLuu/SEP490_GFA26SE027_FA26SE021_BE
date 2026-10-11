using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed class TenantWorkspaceService(
    ITenantWorkspaceRepository repository,
    ITenantAccessAuthorizer accessAuthorizer,
    TimeProvider timeProvider,
    ITenantOperationalGate operationalGate) : ITenantWorkspaceService
{
    public async Task<TenantProfileResponse> GetProfileAsync(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.ProfileRead);
        await operationalGate.EnsureAsync(tenantId, timeProvider.GetUtcNow(), cancellationToken);
        var profile = await repository.GetProfileAsync(tenantId, cancellationToken)
            ?? throw new NotFoundException($"TenantProfile for Tenant '{tenantId}' was not found.");
        return MapProfile(profile);
    }

    public async Task<TenantProfileResponse> UpdateProfileAsync(
        Guid tenantId,
        UpdateTenantProfileRequest request,
        CancellationToken cancellationToken)
    {
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.ProfileUpdate);
        await operationalGate.EnsureAsync(tenantId, timeProvider.GetUtcNow(), cancellationToken);
        var profile = await repository.UpdateProfileAsync(
            tenantId,
            request.DisplayName,
            request.ShortName,
            request.Description,
            request.WebsiteUrl,
            request.ContactEmail,
            request.ContactPhone,
            request.AddressText,
            timeProvider.GetUtcNow(),
            cancellationToken);
        return MapProfile(profile);
    }

    public async Task<TenantBrandingResponse> GetBrandingAsync(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.BrandingRead);
        await operationalGate.EnsureAsync(tenantId, timeProvider.GetUtcNow(), cancellationToken);
        var branding = await repository.GetBrandingAsync(tenantId, cancellationToken)
            ?? throw new NotFoundException($"TenantBranding for Tenant '{tenantId}' was not found.");
        return MapBranding(branding);
    }

    public async Task<TenantBrandingResponse> UpdateBrandingAsync(
        Guid tenantId,
        UpdateTenantBrandingRequest request,
        CancellationToken cancellationToken)
    {
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.BrandingUpdate);
        await operationalGate.EnsureAsync(tenantId, timeProvider.GetUtcNow(), cancellationToken);
        ValidateColor(request.PrimaryColor, nameof(request.PrimaryColor));
        ValidateColor(request.SecondaryColor, nameof(request.SecondaryColor));
        var branding = await repository.UpsertBrandingAsync(
            tenantId,
            request.LogoObjectKey,
            request.FaviconObjectKey,
            request.PrimaryColor,
            request.SecondaryColor,
            timeProvider.GetUtcNow(),
            cancellationToken);
        return MapBranding(branding);
    }

    public async Task<IReadOnlyList<TenantSettingResponse>> GetSettingsAsync(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.SettingRead);
        await operationalGate.EnsureAsync(tenantId, timeProvider.GetUtcNow(), cancellationToken);
        var settings = await repository.GetSettingsAsync(tenantId, cancellationToken);
        return settings.Select(MapSetting).ToArray();
    }

    public async Task<TenantSettingResponse> UpsertSettingAsync(
        Guid tenantId,
        string key,
        UpsertTenantSettingRequest request,
        CancellationToken cancellationToken)
    {
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.SettingUpdate);
        await operationalGate.EnsureAsync(tenantId, timeProvider.GetUtcNow(), cancellationToken);
        TenantFeaturePreferences.EnsureGenericKeyAllowed(key);
        var setting = await repository.UpsertSettingAsync(
            tenantId,
            key,
            request.Value,
            request.ValueType,
            timeProvider.GetUtcNow(),
            cancellationToken);
        return MapSetting(setting);
    }

    private static TenantProfileResponse MapProfile(TenantProfile profile) =>
        new(
            profile.DisplayName,
            profile.ShortName,
            profile.Description,
            profile.WebsiteUrl,
            profile.ContactEmail,
            profile.ContactPhone,
            profile.AddressText,
            profile.UpdatedAt);

    private static void ValidateColor(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        var color = value.Trim();
        if (color.Length != 7 || color[0] != '#' || !color.Skip(1).All(Uri.IsHexDigit))
            throw new ApplicationValidationException($"{name} must be a hexadecimal color in #RRGGBB format.");
    }

    private static TenantBrandingResponse MapBranding(TenantBranding branding) =>
        new(
            branding.LogoObjectKey,
            branding.FaviconObjectKey,
            branding.PrimaryColor,
            branding.SecondaryColor,
            branding.UpdatedAt);

    private static TenantSettingResponse MapSetting(TenantSetting setting) =>
        new(
            setting.TenantSettingId,
            setting.SettingKey,
            setting.SettingValue,
            setting.ValueType,
            setting.UpdatedAt);
}
