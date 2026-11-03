using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenants;
public sealed record TenantReadResult(Tenant Tenant, Guid? SourceRegistrationId);
public interface ITenantStore
{
    Task<(IReadOnlyList<TenantReadResult> Items, int TotalCount)> GetPageAsync(TenantStatus? status, int page, int pageSize, CancellationToken cancellationToken);
    Task<TenantReadResult?> GetDetailsAsync(Guid tenantId, CancellationToken cancellationToken);
}
