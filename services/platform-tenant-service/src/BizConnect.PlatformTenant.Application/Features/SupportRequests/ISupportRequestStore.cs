using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;
public interface ISupportRequestStore
{
    Task<SupportRequestData?> GetTenantRequestAsync(Guid tenantId, Guid requestId, CancellationToken cancellationToken);
    Task<SupportRequestData?> GetCompanyRequestAsync(Guid companyId, Guid requestId, CancellationToken cancellationToken);
    Task<SupportRequestData?> GetByIdAsync(Guid requestId, CancellationToken cancellationToken);
    Task<Tenant?> TenantAsync(Guid id, CancellationToken ct);
    Task<string?> RecipientNameAsync(Guid tenant, CancellationToken ct);
}
