using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Abstractions;

public sealed record SupportRequestListItemResponse(Guid SupportRequestId, Guid? TenantId,
    string Category, string Subject, SupportRequestStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? ResolvedAt,
    Guid? RequesterCompanyId = null, Guid? RecipientTenantId = null, string? RecipientName = null)
{
    public SupportChannel Channel => SupportRouting.Channel(RequesterCompanyId, RecipientTenantId);
    public string CategoryLabel => Support.SupportIssueCatalog.Label(Category);
}

/// <summary>Directory entry for an association open to membership discovery: identity and public display name only.</summary>
public sealed record AssociationDirectoryItemResponse(Guid TenantId, string DisplayName, string? ShortName);

public sealed record AssociationColorsResponse(Guid TenantId, string? PrimaryColor, string? SecondaryColor, string? DisplayName = null, string? Subdomain = null);

public sealed record SupportRequestFilter(string? Category = null, string? Search = null, SupportRequestStatus? Status = null, SupportChannel? Channel = null);

public interface IPlatformListQueries
{
    Task<PagedResponse<AssociationRegistrationListItemResponse>> GetMyRegistrationsAsync(Guid accountId, int page, int pageSize, CancellationToken ct);
    Task<PagedResponse<SupportRequestListItemResponse>> GetSupportRequestsAsync(Guid? tenantId, int page, int pageSize, CancellationToken ct, SupportRequestFilter? filter = null);
    Task<PagedResponse<SupportRequestListItemResponse>> GetCompanySupportRequestsAsync(Guid companyId, int page, int pageSize, CancellationToken ct);
    Task<AssociationColorsResponse> GetAssociationColorsAsync(Guid tenantId, CancellationToken ct);
    Task<PagedResponse<AssociationDirectoryItemResponse>> GetAssociationDirectoryAsync(string? search, int page, int pageSize, CancellationToken ct);
}
