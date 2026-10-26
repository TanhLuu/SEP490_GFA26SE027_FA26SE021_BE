namespace BizConnect.PlatformTenant.Application.Support;

public interface ISupportService
{
    Task<SupportRequestResponse> CreateAsync(Guid tenantId, CreateSupportRequest request, CancellationToken ct);
    Task<SupportRequestResponse> GetTenantRequestAsync(Guid tenantId, Guid requestId, CancellationToken ct);
    Task<SupportRequestResponse> GetByIdAsync(Guid requestId, CancellationToken ct);
}
