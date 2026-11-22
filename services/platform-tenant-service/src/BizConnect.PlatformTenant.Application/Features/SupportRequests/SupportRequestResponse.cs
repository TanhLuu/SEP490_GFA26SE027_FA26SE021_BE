using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;
public sealed record SupportRequestResponse(Guid SupportRequestId, Guid? TenantId, Guid RequesterAccountId, string Subject, string Description, SupportRequestStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? ResolvedAt, long Version = 0, string? ResolutionText = null, Guid? RequesterCompanyId = null, Guid? RecipientTenantId = null, string? RecipientName = null)
{
    public SupportChannel Channel => RequesterCompanyId is null ? SupportChannel.AA_TO_SA : RecipientTenantId is null ? SupportChannel.BUSINESS_TO_SA : SupportChannel.BUSINESS_TO_AA;
}
