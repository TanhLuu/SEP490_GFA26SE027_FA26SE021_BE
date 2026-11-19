using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.Tenants;
public interface ITenantStore
{
    Task<IReadOnlyList<Guid>> SearchIdsAsync(string search, CancellationToken ct);
    Task<(IReadOnlyList<TenantReadResult> Items, int TotalCount)> GetPageAsync(TenantStatus? status, int page, int pageSize, CancellationToken cancellationToken);
    Task<TenantReadResult?> GetDetailsAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantNameResponse>> GetNamesAsync(IReadOnlyCollection<Guid> tenantIds, CancellationToken cancellationToken);
}
