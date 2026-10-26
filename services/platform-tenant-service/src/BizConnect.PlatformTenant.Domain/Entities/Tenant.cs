using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class Tenant
{
    private readonly List<TenantStatusHistory> _statusHistory = [];
    private readonly List<TenantSubscription> _subscriptions = [];

    private Tenant()
    {
    }

    public Guid TenantId { get; private set; }

    public string TenantCode { get; private set; } = string.Empty;

    public string LegalName { get; private set; } = string.Empty;

    public TenantStatus Status { get; private set; }

    public DateTimeOffset? ProvisionedAt { get; private set; }

    public DateTimeOffset? ActivatedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public long Version { get; private set; }

    /// <summary>DNS label of the association's portal (for example `hoabinh` in `hoabinh.bizconnect.vn`); null = none.</summary>
    public string? Subdomain { get; private set; }

    public TenantProfile? Profile { get; private set; }

    public TenantBranding? Branding { get; private set; }


    public IReadOnlyCollection<TenantStatusHistory> StatusHistory => _statusHistory;

    public IReadOnlyCollection<TenantSubscription> Subscriptions => _subscriptions;

    public static Tenant CreatePending(
        Guid tenantId,
        string? tenantCode,
        string? legalName,
        Guid changedByAccountId,
        DateTimeOffset createdAt)
    {
        Guard.NotEmpty(tenantId, nameof(TenantId));
        Guard.NotEmpty(changedByAccountId, nameof(changedByAccountId));
        var timestamp = createdAt.ToUniversalTime();
        var tenant = new Tenant
        {
            TenantId = tenantId,
            TenantCode = Guard.Required(tenantCode, 50, nameof(TenantCode)),
            LegalName = Guard.Required(legalName, 255, nameof(LegalName)),
            Status = TenantStatus.PENDING,
            CreatedAt = timestamp,
            UpdatedAt = timestamp,
            Version = 1
        };
        tenant._statusHistory.Add(new TenantStatusHistory(
            tenantId,
            fromStatus: null,
            TenantStatus.PENDING,
            changedByAccountId,
            timestamp));
        return tenant;
    }

    /// <summary>Applies a legal name the platform approved on a change request.</summary>
    public void ChangeLegalName(string? legalName, DateTimeOffset changedAt)
    {
        LegalName = Guard.Required(legalName, 255, nameof(LegalName));
        UpdatedAt = changedAt.ToUniversalTime();
        Version++;
    }

    /// <summary>The association has finished provisioning and is currently active.</summary>
    public bool CanManageSubdomain() => Status == TenantStatus.ACTIVE && ProvisionedAt is not null && ActivatedAt is not null;

    /// <summary>Assigns or clears a normalized portal label after activation.</summary>
    public bool ChangeSubdomain(string? subdomain, DateTimeOffset changedAt)
    {
        if (!CanManageSubdomain())
            throw new DomainValidationException("Complete association provisioning and activation before assigning a subdomain.");
        if (subdomain is not null && !System.Text.RegularExpressions.Regex.IsMatch(subdomain, "^[a-z0-9](?:[a-z0-9-]{1,61}[a-z0-9])?$"))
        {
            throw new DomainValidationException("Subdomain must be a lowercase DNS label of 3 to 63 characters.");
        }

        if (Subdomain == subdomain)
        {
            return false;
        }

        Subdomain = subdomain;
        UpdatedAt = changedAt.ToUniversalTime();
        Version++;
        return true;
    }

    public bool StartProvisioning(DateTimeOffset startedAt)
    {
        if (Status == TenantStatus.PROVISIONING)
        {
            return false;
        }

        if (Status != TenantStatus.PENDING)
        {
            throw new DomainValidationException(
                $"Tenant cannot start provisioning while status is {Status}.");
        }

        var timestamp = startedAt.ToUniversalTime();
        Status = TenantStatus.PROVISIONING;
        UpdatedAt = timestamp;
        Version++;
        _statusHistory.Add(new TenantStatusHistory(
            TenantId,
            TenantStatus.PENDING,
            TenantStatus.PROVISIONING,
            changedByAccountId: null,
            timestamp));
        return true;
    }

    public bool Activate(DateTimeOffset activatedAt)
    {
        if (Status == TenantStatus.ACTIVE)
        {
            return false;
        }

        if (Status != TenantStatus.PROVISIONING)
        {
            throw new DomainValidationException(
                $"Tenant cannot be activated while status is {Status}.");
        }

        var timestamp = activatedAt.ToUniversalTime();
        Status = TenantStatus.ACTIVE;
        ProvisionedAt = timestamp;
        ActivatedAt = timestamp;
        UpdatedAt = timestamp;
        Version++;
        _statusHistory.Add(new TenantStatusHistory(
            TenantId,
            TenantStatus.PROVISIONING,
            TenantStatus.ACTIVE,
            changedByAccountId: null,
            timestamp));
        return true;
    }

    public bool Suspend(Guid actor, string reason, DateTimeOffset at) =>
        Transition(TenantStatus.ACTIVE, TenantStatus.SUSPENDED, actor, at, SuspensionReason(reason));

    public bool Restore(Guid actor, string reason, DateTimeOffset at) =>
        Transition(TenantStatus.SUSPENDED, TenantStatus.ACTIVE, actor, at, SuspensionReason(reason));

    private static string SuspensionReason(string reason)
    {
        var normalized = Guard.Required(reason, 500, nameof(reason));
        if (normalized.Any(char.IsControl)) throw new DomainValidationException("Reason contains invalid characters.");
        return normalized;
    }

    public bool Reactivate(Guid changedByAccountId, DateTimeOffset changedAt)
    {
        if (Status == TenantStatus.ACTIVE)
        {
            return false;
        }

        if (Status != TenantStatus.CLOSED)
        {
            throw new DomainValidationException(
                $"Tenant cannot be reactivated while status is {Status}.");
        }

        var changed = Transition(Status, TenantStatus.ACTIVE, changedByAccountId, changedAt);
        ClosedAt = null;
        return changed;
    }

    public bool StartClosing(Guid changedByAccountId, DateTimeOffset changedAt)
    {
        if (Status == TenantStatus.CLOSING)
        {
            return false;
        }

        if (Status != TenantStatus.ACTIVE)
        {
            throw new DomainValidationException(
                $"Tenant cannot start closing while status is {Status}.");
        }

        var fromStatus = Status;
        var timestamp = changedAt.ToUniversalTime();
        Guard.NotEmpty(changedByAccountId, nameof(changedByAccountId));
        Status = TenantStatus.CLOSING;
        UpdatedAt = timestamp;
        Version++;
        _statusHistory.Add(new TenantStatusHistory(
            TenantId,
            fromStatus,
            TenantStatus.CLOSING,
            changedByAccountId,
            timestamp));
        return true;
    }

    public bool Close(Guid changedByAccountId, DateTimeOffset changedAt)
    {
        if (Status == TenantStatus.CLOSED)
        {
            return false;
        }

        var changed = Transition(
            TenantStatus.CLOSING,
            TenantStatus.CLOSED,
            changedByAccountId,
            changedAt);
        ClosedAt = changedAt.ToUniversalTime();
        return changed;
    }

    private bool Transition(
        TenantStatus requiredStatus,
        TenantStatus nextStatus,
        Guid changedByAccountId,
        DateTimeOffset changedAt,
        string? reason = null)
    {
        if (Status != requiredStatus)
        {
            throw new DomainValidationException(
                $"Tenant cannot transition from {Status} to {nextStatus}.");
        }

        var timestamp = changedAt.ToUniversalTime();
        Guard.NotEmpty(changedByAccountId, nameof(changedByAccountId));
        Status = nextStatus;
        UpdatedAt = timestamp;
        Version++;
        _statusHistory.Add(new TenantStatusHistory(
            TenantId,
            requiredStatus,
            nextStatus,
            changedByAccountId,
            timestamp, reason));
        return true;
    }
}
