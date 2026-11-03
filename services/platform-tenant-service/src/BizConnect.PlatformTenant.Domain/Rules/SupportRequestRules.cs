

using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Rules;

public static class SupportRequestRules
{
    public static SupportRequest Create(Guid tenantId, Guid requesterAccountId,
        string? subject, string? description, DateTimeOffset createdAt)
    {
        Guard.NotEmpty(tenantId, nameof(SupportRequest.TenantId));
        var request = New(requesterAccountId, subject, description, createdAt);
        request.TenantId = tenantId;
        return request;
    }
    public static SupportRequest CreateForCompany(Guid companyId, Guid requesterAccountId,
        string? subject, string? description, DateTimeOffset createdAt, Guid? recipientTenantId = null)
    {
        Guard.NotEmpty(companyId, nameof(SupportRequest.RequesterCompanyId));
        if (recipientTenantId == Guid.Empty) throw new DomainValidationException("Invalid support recipient.");
        var request = New(requesterAccountId, subject, description, createdAt);
        request.RequesterCompanyId = companyId;
        request.RecipientTenantId = recipientTenantId;
        return request;
    }
    private static SupportRequest New(Guid account, string? subject, string? description, DateTimeOffset now)
    {
        Guard.NotEmpty(account, nameof(SupportRequest.RequesterAccountId));
        return new SupportRequest {
            SupportRequestId = Guid.NewGuid(), RequesterAccountId = account,
            Subject = Guard.Required(subject, 200, nameof(SupportRequest.Subject)),
            Description = Guard.Required(description, 8000, nameof(SupportRequest.Description)),
            Status = SupportRequestStatus.OPEN, CreatedAt = now.ToUniversalTime()
        };
    }
    public static void Reply(this SupportRequest supportRequest, bool receiver)
    {
        if (supportRequest.Status == SupportRequestStatus.RESOLVED)
            throw new DomainValidationException("Reopen a resolved support request before replying.");
        if (receiver && supportRequest.Status == SupportRequestStatus.OPEN) supportRequest.Status = SupportRequestStatus.IN_PROGRESS;
    }
    public static void Resolve(this SupportRequest supportRequest, DateTimeOffset now, string resolution)
    {
        if (supportRequest.Status != SupportRequestStatus.IN_PROGRESS)
            throw new DomainValidationException("Reply to the request before resolving it.");
        supportRequest.ResolutionText = Guard.Required(resolution, 8000, nameof(supportRequest.ResolutionText));
        supportRequest.Status = SupportRequestStatus.RESOLVED;
        supportRequest.ResolvedAt = now.ToUniversalTime();
    }
    public static void Reopen(this SupportRequest supportRequest)
    {
        if (supportRequest.Status != SupportRequestStatus.RESOLVED)
            throw new DomainValidationException("Only a resolved support request can be reopened.");
        supportRequest.Status = SupportRequestStatus.IN_PROGRESS;
        supportRequest.ResolvedAt = null;
        supportRequest.ResolutionText = null;
    }
    public static void AdvanceVersion(this SupportRequest supportRequest) => supportRequest.Version++;
}
