using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class SupportRequest
{
    private SupportRequest() { }
    public Guid SupportRequestId { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid? RequesterCompanyId { get; private set; }
    public Guid? RecipientTenantId { get; private set; }
    public Tenant? RecipientTenant { get; private set; }
    public Guid RequesterAccountId { get; private set; }
    public string Subject { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public SupportRequestStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }
    public string? ResolutionText { get; private set; }
    public long Version { get; private set; }
    public Tenant? Tenant { get; private set; }

    public static SupportRequest Create(Guid tenantId, Guid requesterAccountId,
        string? subject, string? description, DateTimeOffset createdAt)
    {
        Guard.NotEmpty(tenantId, nameof(TenantId));
        var request = New(requesterAccountId, subject, description, createdAt);
        request.TenantId = tenantId;
        return request;
    }

    public static SupportRequest CreateForCompany(Guid companyId, Guid requesterAccountId,
        string? subject, string? description, DateTimeOffset createdAt, Guid? recipientTenantId = null)
    {
        Guard.NotEmpty(companyId, nameof(RequesterCompanyId));
        if (recipientTenantId == Guid.Empty) throw new DomainValidationException("Invalid support recipient.");
        var request = New(requesterAccountId, subject, description, createdAt);
        request.RequesterCompanyId = companyId;
        request.RecipientTenantId = recipientTenantId;
        return request;
    }

    private static SupportRequest New(Guid account, string? subject, string? description, DateTimeOffset now)
    {
        Guard.NotEmpty(account, nameof(RequesterAccountId));
        return new SupportRequest {
            SupportRequestId = Guid.NewGuid(), RequesterAccountId = account,
            Subject = Guard.Required(subject, 200, nameof(Subject)),
            Description = Guard.Required(description, 8000, nameof(Description)),
            Status = SupportRequestStatus.OPEN, CreatedAt = now.ToUniversalTime()
        };
    }

    public void Reply(bool receiver)
    {
        if (Status == SupportRequestStatus.RESOLVED)
            throw new DomainValidationException("Reopen a resolved support request before replying.");
        if (receiver && Status == SupportRequestStatus.OPEN) Status = SupportRequestStatus.IN_PROGRESS;
    }

    public void Resolve(DateTimeOffset now, string resolution)
    {
        if (Status != SupportRequestStatus.IN_PROGRESS)
            throw new DomainValidationException("Reply to the request before resolving it.");
        ResolutionText = Guard.Required(resolution, 8000, nameof(ResolutionText));
        Status = SupportRequestStatus.RESOLVED;
        ResolvedAt = now.ToUniversalTime();
    }

    public void Reopen()
    {
        if (Status != SupportRequestStatus.RESOLVED)
            throw new DomainValidationException("Only a resolved support request can be reopened.");
        Status = SupportRequestStatus.IN_PROGRESS;
        ResolvedAt = null;
        ResolutionText = null;
    }

    public void AdvanceVersion() => Version++;
}
