using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantSites;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;

namespace BizConnect.PlatformTenant.Application.Common;
public interface IPlatformListStore
{
    Task<PagedResponse<AssociationRegistrationListItemResponse>> GetMyRegistrationsAsync(Guid accountId, int page, int pageSize, CancellationToken ct);
    Task<PagedResponse<SupportRequestListItemResponse>> GetSupportRequestsAsync(Guid? tenantId, int page, int pageSize, CancellationToken ct, SupportRequestFilter? filter = null);
    Task<PagedResponse<SupportRequestListItemResponse>> GetCompanySupportRequestsAsync(Guid companyId, int page, int pageSize, CancellationToken ct);
    Task<AssociationColorsResponse?> GetAssociationColorsAsync(Guid tenantId, CancellationToken ct);
    Task<PagedResponse<AssociationDirectoryItemResponse>> GetAssociationDirectoryAsync(string? search, int page, int pageSize, CancellationToken ct);
    Task<bool> TenantExistsAsync(Guid id, CancellationToken ct);
}
