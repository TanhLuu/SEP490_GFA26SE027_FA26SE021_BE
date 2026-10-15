namespace BizConnect.PlatformTenant.Application.Tenants;

public interface ITenantWorkspaceService
{
    Task<TenantProfileResponse> GetProfileAsync(
        Guid tenantId,
        CancellationToken cancellationToken);

    Task<TenantProfileResponse> UpdateProfileAsync(
        Guid tenantId,
        UpdateTenantProfileRequest request,
        CancellationToken cancellationToken);

    Task<TenantBrandingResponse> GetBrandingAsync(
        Guid tenantId,
        CancellationToken cancellationToken);

    Task<TenantBrandingResponse> UpdateBrandingAsync(
        Guid tenantId,
        UpdateTenantBrandingRequest request,
        CancellationToken cancellationToken);
}
