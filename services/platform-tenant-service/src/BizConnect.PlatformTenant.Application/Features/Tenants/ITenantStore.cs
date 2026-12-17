using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.Tenants;
public interface ITenantStore
{
    Task<IReadOnlyList<Guid>> SearchIdsAsync(string search, CancellationToken ct);
    Task<(IReadOnlyList<TenantReadResult> Items, int TotalCount)> GetPageAsync(TenantStatus? status, int page, int pageSize, CancellationToken cancellationToken, string? search = null);
    /// <summary>Associations in one of <paramref name="statuses"/>, newest first; <paramref name="search"/> matches the legal name or code ignoring accents.</summary>
    Task<(IReadOnlyList<TenantListItem> Items, int TotalCount)> GetListAsync(string? search, IReadOnlyCollection<TenantStatus> statuses, int page, int pageSize, CancellationToken ct);
    Task<TenantReadResult?> GetDetailsAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantNameResponse>> GetNamesAsync(IReadOnlyCollection<Guid> tenantIds, CancellationToken cancellationToken);
}
