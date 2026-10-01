using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Tenants;

public interface ITenantOnboardingService
{
    Task<AssociationRegistrationApprovalResponse> ApproveRegistrationAsync(
        Guid registrationId,
        CancellationToken cancellationToken);

    Task<PagedResponse<TenantSummaryResponse>> GetTenantsAsync(
        TenantStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<TenantDetailResponse> GetTenantAsync(
        Guid tenantId,
        CancellationToken cancellationToken);
}
