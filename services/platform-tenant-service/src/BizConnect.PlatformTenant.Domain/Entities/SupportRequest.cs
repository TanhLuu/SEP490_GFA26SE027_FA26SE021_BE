using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class SupportRequest
{
    private readonly List<SupportAccessGrant> _accessGrants = [];

    private SupportRequest()
    {
    }

    public Guid SupportRequestId { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid RequesterAccountId { get; private set; }
    public string Category { get; private set; } = string.Empty;
    public string Subject { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public SupportRequestStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }
    public Tenant Tenant { get; private set; } = null!;
    public IReadOnlyCollection<SupportAccessGrant> AccessGrants => _accessGrants;

    public static SupportRequest Create(
        Guid tenantId,
        Guid requesterAccountId,
        string? category,
        string? subject,
        string? description,
        DateTimeOffset createdAt)
    {
        Guard.NotEmpty(tenantId, nameof(TenantId));
        Guard.NotEmpty(requesterAccountId, nameof(RequesterAccountId));
        return new SupportRequest
        {
            SupportRequestId = Guid.NewGuid(),
            TenantId = tenantId,
            RequesterAccountId = requesterAccountId,
            Category = Guard.Required(category, 80, nameof(Category)),
            Subject = Guard.Required(subject, 200, nameof(Subject)),
            Description = Guard.Required(description, nameof(Description)),
            Status = SupportRequestStatus.OPEN,
            CreatedAt = createdAt.ToUniversalTime()
        };
    }

    public bool Start()
    {
        if (Status == SupportRequestStatus.IN_PROGRESS)
        {
            return false;
        }

        EnsureStatus(SupportRequestStatus.OPEN, "start");
        Status = SupportRequestStatus.IN_PROGRESS;
        return true;
    }

    public bool Resolve(DateTimeOffset resolvedAt)
    {
        if (Status == SupportRequestStatus.RESOLVED)
        {
            return false;
        }

        if (Status is not (SupportRequestStatus.OPEN or SupportRequestStatus.IN_PROGRESS))
        {
            throw new DomainValidationException(
                $"Support request cannot be resolved while status is {Status}.");
        }

        Status = SupportRequestStatus.RESOLVED;
        ResolvedAt = resolvedAt.ToUniversalTime();
        return true;
    }

    public bool Close()
    {
        if (Status == SupportRequestStatus.CLOSED)
        {
            return false;
        }

        EnsureStatus(SupportRequestStatus.RESOLVED, "close");
        Status = SupportRequestStatus.CLOSED;
        return true;
    }

    public bool Cancel()
    {
        if (Status == SupportRequestStatus.CANCELLED)
        {
            return false;
        }

        EnsureStatus(SupportRequestStatus.OPEN, "cancel");
        Status = SupportRequestStatus.CANCELLED;
        return true;
    }

    private void EnsureStatus(SupportRequestStatus required, string operation)
    {
        if (Status != required)
        {
            throw new DomainValidationException(
                $"Support request cannot {operation} while status is {Status}.");
        }
    }
}
