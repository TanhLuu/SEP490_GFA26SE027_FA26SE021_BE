using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.TenantSupportRequests;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests;
public interface ISupportRequestStore
{
    Task<SupportRequestResponse?> GetTenantRequestAsync(Guid tenantId, Guid requestId, CancellationToken cancellationToken);
    Task<SupportRequestResponse?> GetCompanyRequestAsync(Guid companyId, Guid requestId, CancellationToken cancellationToken);
    Task<SupportRequestResponse?> GetByIdAsync(Guid requestId, CancellationToken cancellationToken);
    Task<Tenant?> TenantAsync(Guid id, CancellationToken ct);
    Task<string?> RecipientNameAsync(Guid tenant, CancellationToken ct);
}
