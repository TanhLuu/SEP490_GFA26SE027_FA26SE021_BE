using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists;
public sealed record SupportRequestListItemResponse(Guid SupportRequestId, Guid? TenantId, string Subject, SupportRequestStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? ResolvedAt, Guid? RequesterCompanyId = null, Guid? RecipientTenantId = null, string? RecipientName = null)
{
    public SupportChannel Channel => RequesterCompanyId is null ? SupportChannel.AA_TO_SA : RecipientTenantId is null ? SupportChannel.BUSINESS_TO_SA : SupportChannel.BUSINESS_TO_AA;
}

/// <summary>Directory entry for an association open to membership discovery: identity and public display name only.</summary>
/// <summary>LegalVerifiedAt: when the platform approved the association's legal dossier (null: not verified).</summary>
public sealed record AssociationDirectoryItemResponse(Guid TenantId, string DisplayName, string? ShortName, DateTimeOffset? LegalVerifiedAt = null);
public sealed record AssociationColorsResponse(Guid TenantId, string? PrimaryColor, string? SecondaryColor, string? DisplayName = null, string? Subdomain = null, string? LogoUrl = null);
public sealed record SupportRequestFilter(string? Search = null, SupportRequestStatus? Status = null, SupportChannel? Channel = null);
public interface IPlatformListStore
{
    Task<PagedResponse<AssociationRegistrationListItemResponse>> GetMyRegistrationsAsync(Guid accountId, int page, int pageSize, CancellationToken ct);
    Task<PagedResponse<SupportRequestListItemResponse>> GetSupportRequestsAsync(Guid? tenantId, int page, int pageSize, CancellationToken ct, SupportRequestFilter? filter = null);
    Task<PagedResponse<SupportRequestListItemResponse>> GetCompanySupportRequestsAsync(Guid companyId, int page, int pageSize, CancellationToken ct);
    Task<AssociationColorsResponse?> GetAssociationColorsAsync(Guid tenantId, CancellationToken ct);
    Task<PagedResponse<AssociationDirectoryItemResponse>> GetAssociationDirectoryAsync(string? search, int page, int pageSize, CancellationToken ct);
    Task<bool> TenantExistsAsync(Guid id, CancellationToken ct);
}
