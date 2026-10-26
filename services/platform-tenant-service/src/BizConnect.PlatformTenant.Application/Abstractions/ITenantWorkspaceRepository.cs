using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface ITenantWorkspaceRepository
{
    Task<TenantProfile?> GetProfileAsync(Guid tenantId, CancellationToken cancellationToken);

    Task<TenantProfile> UpdateProfileAsync(
        Guid tenantId,
        string? description,
        Guid actorId,
        DateTimeOffset updatedAt,
        DateTimeOffset? expectedUpdatedAt,
        CancellationToken cancellationToken);

    Task<TenantBranding?> GetBrandingAsync(Guid tenantId, CancellationToken cancellationToken);

    Task<TenantBranding> UpsertBrandingAsync(
        Guid tenantId,
        string? logoObjectKey,
        string? faviconObjectKey,
        string? primaryColor,
        string? secondaryColor,
        Guid actorId,
        DateTimeOffset updatedAt,
        DateTimeOffset? expectedUpdatedAt,
        CancellationToken cancellationToken);
}
