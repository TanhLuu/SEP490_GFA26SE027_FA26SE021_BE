using BizConnect.PlatformTenant.Application.Support;

namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface ISupportRepository
{
    Task<SupportRequestResponse> CreateAsync(Guid tenantId, Guid requesterId, CreateSupportRequest request, DateTimeOffset now, CancellationToken cancellationToken);
    Task<IReadOnlyList<SupportRequestResponse>> GetTenantRequestsAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<SupportRequestResponse?> GetTenantRequestAsync(Guid tenantId, Guid requestId, CancellationToken cancellationToken);
    Task<SupportRequestResponse> CancelAsync(Guid tenantId, Guid requestId, CancellationToken cancellationToken);
    Task<IReadOnlyList<SupportRequestResponse>> GetAllAsync(CancellationToken cancellationToken);
    Task<SupportRequestResponse?> GetByIdAsync(Guid requestId, CancellationToken cancellationToken);
    Task<SupportRequestResponse> StartAsync(Guid requestId, CancellationToken cancellationToken);
    Task<SupportRequestResponse> ResolveAsync(Guid requestId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<SupportRequestResponse> CloseAsync(Guid requestId, CancellationToken cancellationToken);
    Task<SupportAccessGrantResponse> GrantAccessAsync(Guid requestId, CreateSupportAccessGrantRequest request, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<SupportAccessGrantResponse> RevokeAccessAsync(Guid requestId, Guid grantId, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<bool> IsAccessGrantedAsync(Guid accountId, Guid tenantId, string scopeCode, DateTimeOffset now, CancellationToken cancellationToken);
}
