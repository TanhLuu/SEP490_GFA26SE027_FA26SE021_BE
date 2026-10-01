namespace BizConnect.PlatformTenant.Application.Support;

public interface ISupportService
{
    Task<SupportRequestResponse> CreateAsync(Guid tenantId, CreateSupportRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<SupportRequestResponse>> GetTenantRequestsAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<SupportRequestResponse> GetTenantRequestAsync(Guid tenantId, Guid requestId, CancellationToken cancellationToken);
    Task<SupportRequestResponse> CancelAsync(Guid tenantId, Guid requestId, CancellationToken cancellationToken);
    Task<IReadOnlyList<SupportRequestResponse>> GetAllAsync(CancellationToken cancellationToken);
    Task<SupportRequestResponse> GetByIdAsync(Guid requestId, CancellationToken cancellationToken);
    Task<SupportRequestResponse> StartAsync(Guid requestId, CancellationToken cancellationToken);
    Task<SupportRequestResponse> ResolveAsync(Guid requestId, CancellationToken cancellationToken);
    Task<SupportRequestResponse> CloseAsync(Guid requestId, CancellationToken cancellationToken);
    Task<SupportAccessGrantResponse> GrantAccessAsync(Guid requestId, CreateSupportAccessGrantRequest request, CancellationToken cancellationToken);
    Task<SupportAccessGrantResponse> RevokeAccessAsync(Guid requestId, Guid grantId, CancellationToken cancellationToken);
}

public interface ISupportAccessService
{
    Task<bool> IsSupportAccessGrantedAsync(Guid accountId, Guid tenantId, string scopeCode, DateTimeOffset now, CancellationToken cancellationToken);
}
