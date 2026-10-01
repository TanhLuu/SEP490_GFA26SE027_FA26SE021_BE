using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Abstractions;

public sealed record SupportRequestListItemResponse(Guid SupportRequestId, Guid TenantId,
    string Category, string Subject, SupportRequestStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? ResolvedAt);

public interface IPlatformListQueries
{
    Task<PagedResponse<AssociationRegistrationListItemResponse>> GetMyRegistrationsAsync(Guid accountId, int page, int pageSize, CancellationToken ct);
    Task<PagedResponse<SupportRequestListItemResponse>> GetSupportRequestsAsync(Guid? tenantId, int page, int pageSize, CancellationToken ct);
}
