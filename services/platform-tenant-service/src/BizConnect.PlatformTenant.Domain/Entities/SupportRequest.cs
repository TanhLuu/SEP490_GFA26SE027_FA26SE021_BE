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
    /// <summary>Requesting association; null for a business owner request. The recipient is stored separately.</summary>
    public Guid? TenantId { get; private set; }
    /// <summary>Requesting company (business owner channel); exactly one of TenantId and this is set.</summary>
    public Guid? RequesterCompanyId { get; private set; }
    public Guid? RecipientTenantId { get; private set; }
    public Tenant? RecipientTenant { get; private set; }
    public Guid RequesterAccountId { get; private set; }
    public SupportCategory Category { get; private set; }
    public Guid? RelatedObjectId { get; private set; }
    public string? SourceScreen { get; private set; }
    public DateTimeOffset? OccurredAt { get; private set; }
    public string Subject { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public SupportRequestStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }
    public string? ResolutionText { get; private set; }
    public DateTimeOffset? AutoCloseAt { get; private set; }
    public DateTimeOffset? ReminderSentAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public Guid? ClosedByAccountId { get; private set; }
    public string? ClosureReason { get; private set; }
    public long Version { get; private set; }
    public Tenant? Tenant { get; private set; }
    public IReadOnlyCollection<SupportAccessGrant> AccessGrants => _accessGrants;

    public static SupportRequest Create(
        Guid tenantId,
        Guid requesterAccountId,
        string? category,
        string? subject,
        string? description,
        DateTimeOffset createdAt, Guid? relatedObjectId = null, string? sourceScreen = null, DateTimeOffset? occurredAt = null)
    {
        Guard.NotEmpty(tenantId, nameof(TenantId));
        Guard.NotEmpty(requesterAccountId, nameof(RequesterAccountId));
        var issue = SupportRouting.Parse(category);
        SupportRouting.EnsureAllowed(issue, SupportChannel.AA_TO_SA);
        ValidateContext(relatedObjectId, sourceScreen);
        return new SupportRequest
        {
            SupportRequestId = Guid.NewGuid(),
            TenantId = tenantId,
            RequesterAccountId = requesterAccountId,
            Category = issue,
            RelatedObjectId = relatedObjectId,
            SourceScreen = sourceScreen?.Trim(),
            OccurredAt = occurredAt?.ToUniversalTime(),
            Subject = Guard.Required(subject, 200, nameof(Subject)),
            Description = Guard.Required(description, 8000, nameof(Description)),
            Status = SupportRequestStatus.OPEN,
            CreatedAt = createdAt.ToUniversalTime()
        };
    }

    public static SupportRequest CreateForCompany(
        Guid companyId,
        Guid requesterAccountId,
        string? category,
        string? subject,
        string? description,
        DateTimeOffset createdAt, Guid? recipientTenantId = null, Guid? relatedObjectId = null, string? sourceScreen = null, DateTimeOffset? occurredAt = null)
    {
        Guard.NotEmpty(companyId, nameof(RequesterCompanyId));
        if (recipientTenantId == Guid.Empty) throw new ArgumentException("Invalid support recipient.");
        Guard.NotEmpty(requesterAccountId, nameof(RequesterAccountId));
        var issue = SupportRouting.Parse(category);
        SupportRouting.EnsureAllowed(issue, SupportRouting.Channel(companyId, recipientTenantId));
        ValidateContext(relatedObjectId, sourceScreen);
        return new SupportRequest
        {
            SupportRequestId = Guid.NewGuid(),
            RequesterCompanyId = companyId,
            RecipientTenantId = recipientTenantId,
            RequesterAccountId = requesterAccountId,
            Category = issue,
            RelatedObjectId = relatedObjectId,
            SourceScreen = sourceScreen?.Trim(),
            OccurredAt = occurredAt?.ToUniversalTime(),
            Subject = Guard.Required(subject, 200, nameof(Subject)),
            Description = Guard.Required(description, 8000, nameof(Description)),
            Status = SupportRequestStatus.OPEN,
            CreatedAt = createdAt.ToUniversalTime()
        };
    }

    private static void ValidateContext(Guid? relatedObjectId, string? screen)
    {
        if (relatedObjectId == Guid.Empty) throw new DomainValidationException("Invalid related object.");
        if (screen is { Length: > 200 } || screen?.Any(char.IsControl) == true)
            throw new DomainValidationException("Source screen must be at most 200 characters.");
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

    public bool Resolve(DateTimeOffset resolvedAt, string resolution)
    {
        var result = Guard.Required(resolution, 8000, nameof(ResolutionText));
        if (Status != SupportRequestStatus.IN_PROGRESS)
        {
            throw new DomainValidationException(
                $"Support request cannot be resolved while status is {Status}.");
        }

        Status = SupportRequestStatus.RESOLVED;
        ResolvedAt = resolvedAt.ToUniversalTime();
        ResolutionText = result;
        AutoCloseAt = ResolvedAt.Value.AddDays(7);
        ReminderSentAt = null;
        return true;
    }

    public bool Close(DateTimeOffset now, Guid? actor, bool automatic = false)
    {
        EnsureStatus(SupportRequestStatus.RESOLVED, "close");
        if (automatic && (AutoCloseAt is null || now < AutoCloseAt))
            throw new DomainValidationException("Support request is not due for automatic closure.");
        if (!automatic && actor is null) throw new DomainValidationException("A confirming account is required.");
        if (!automatic && (AutoCloseAt is null || now >= AutoCloseAt)) throw new DomainValidationException("The confirmation period has ended.");
        Status = SupportRequestStatus.CLOSED;
        ClosedAt = now.ToUniversalTime();
        ClosedByAccountId = automatic ? null : actor;
        ClosureReason = automatic ? "NO_RESPONSE" : RequesterCompanyId is null ? "AA_CONFIRMED" : "BUSINESS_CONFIRMED";
        return true;
    }

    public void WaitForReply()
    {
        EnsureStatus(SupportRequestStatus.IN_PROGRESS, "request information");
        Status = SupportRequestStatus.WAITING_FOR_AA;
    }

    public void Reply(bool admin)
    {
        if (Status is SupportRequestStatus.CLOSED or SupportRequestStatus.CANCELLED or SupportRequestStatus.RESOLVED)
            throw new DomainValidationException("This support request does not accept replies.");
        if (admin && Status == SupportRequestStatus.OPEN) Start();
        if (!admin && Status == SupportRequestStatus.WAITING_FOR_AA) Status = SupportRequestStatus.IN_PROGRESS;
    }

    public void Reopen(DateTimeOffset now)
    {
        EnsureStatus(SupportRequestStatus.RESOLVED, "reopen");
        if (AutoCloseAt is null || now >= AutoCloseAt) throw new DomainValidationException("The confirmation period has ended.");
        Status = SupportRequestStatus.IN_PROGRESS;
        ResolvedAt = null; ResolutionText = null; AutoCloseAt = null; ReminderSentAt = null;
    }

    public bool Remind(DateTimeOffset now)
    {
        if (Status != SupportRequestStatus.RESOLVED || ResolvedAt is null || ReminderSentAt is not null
            || now < ResolvedAt.Value.AddDays(5) || now >= AutoCloseAt) return false;
        ReminderSentAt = now.ToUniversalTime(); return true;
    }

    public void AdvanceVersion() => Version++;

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
