using BizConnect.PlatformTenant.Application.Support;

namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface ISupportRepository
{
    Task<SupportRequestResponse> CreateAsync(Guid tenantId, Guid requesterId, CreateSupportRequest request, DateTimeOffset now, CancellationToken cancellationToken);
    Task<SupportRequestResponse?> GetTenantRequestAsync(Guid tenantId, Guid requestId, CancellationToken cancellationToken);
    Task<SupportRequestResponse> CreateForCompanyAsync(Guid companyId, Guid requesterId, CreateSupportRequest request, DateTimeOffset now, CancellationToken cancellationToken);
    Task<SupportRequestResponse?> GetCompanyRequestAsync(Guid companyId, Guid requestId, CancellationToken cancellationToken);
    Task<SupportRequestResponse?> GetByIdAsync(Guid requestId, CancellationToken cancellationToken);
}
