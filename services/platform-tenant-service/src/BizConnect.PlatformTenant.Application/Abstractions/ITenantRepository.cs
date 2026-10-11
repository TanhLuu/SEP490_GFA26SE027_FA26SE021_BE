using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Abstractions;

public sealed record TenantReadResult(Tenant Tenant, Guid? SourceRegistrationId);

public interface ITenantRepository
{
    Task<(IReadOnlyList<TenantReadResult> Items, int TotalCount)> GetPageAsync(
        TenantStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<TenantReadResult?> GetDetailsAsync(
        Guid tenantId,
        CancellationToken cancellationToken);
}
