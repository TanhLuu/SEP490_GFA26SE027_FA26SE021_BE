using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;
public sealed record SupportRequestListItemResponse(Guid SupportRequestId, Guid? TenantId, string Subject, SupportRequestStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? ResolvedAt, Guid? RequesterCompanyId = null, Guid? RecipientTenantId = null, string? RecipientName = null, SupportAuthorRole? LastAuthorRole = null, DateTimeOffset? LastMessageAt = null)
{
    public SupportChannel Channel => RequesterCompanyId is null ? SupportChannel.AA_TO_SA : RecipientTenantId is null ? SupportChannel.BUSINESS_TO_SA : SupportChannel.BUSINESS_TO_AA;
}
