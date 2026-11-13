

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
    /// <param name="lastFromReceiver">Whether the newest message came from the receiver (null: no message yet).</param>
    public static void Reply(this SupportRequest supportRequest, bool receiver, bool? lastFromReceiver = null)
    {
        if (supportRequest.Status == SupportRequestStatus.RESOLVED)
            throw new DomainValidationException("The support request is resolved and closed; send a new request instead.");
        if (lastFromReceiver == receiver)
            throw new DomainValidationException("Wait for the other side to reply before sending another message.");
        if (receiver && supportRequest.Status == SupportRequestStatus.OPEN) supportRequest.Status = SupportRequestStatus.IN_PROGRESS;
    }
    public static void Resolve(this SupportRequest supportRequest, DateTimeOffset now, string resolution)
    {
        // The receiver may end a request at once (no reply needed first); a resolved one stays resolved.
        if (supportRequest.Status == SupportRequestStatus.RESOLVED)
            throw new DomainValidationException("The support request is already resolved.");
        supportRequest.ResolutionText = Guard.Required(resolution, 8000, nameof(supportRequest.ResolutionText));
        supportRequest.Status = SupportRequestStatus.RESOLVED;
        supportRequest.ResolvedAt = now.ToUniversalTime();
    }
    public static void AdvanceVersion(this SupportRequest supportRequest) => supportRequest.Version++;
}
