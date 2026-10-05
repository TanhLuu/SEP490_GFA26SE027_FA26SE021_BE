using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class Tenant
{
    private readonly List<TenantSetting> _settings = [];
    private readonly List<TenantStatusHistory> _statusHistory = [];
    private readonly List<TenantSubscription> _subscriptions = [];

    private Tenant()
    {
    }

    public Guid TenantId { get; private set; }

    public string TenantCode { get; private set; } = string.Empty;

    public string LegalName { get; private set; } = string.Empty;

    public TenantStatus Status { get; private set; }

    public string Timezone { get; private set; } = string.Empty;

    public string Locale { get; private set; } = string.Empty;

    public DateTimeOffset? ProvisionedAt { get; private set; }

    public DateTimeOffset? ActivatedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public long Version { get; private set; }

    public TenantProfile? Profile { get; private set; }

    public TenantBranding? Branding { get; private set; }

    public IReadOnlyCollection<TenantSetting> Settings => _settings;

    public IReadOnlyCollection<TenantStatusHistory> StatusHistory => _statusHistory;

    public IReadOnlyCollection<TenantSubscription> Subscriptions => _subscriptions;

    public static Tenant CreatePending(
        Guid tenantId,
        string? tenantCode,
        string? legalName,
        string? timezone,
        string? locale,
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
            Timezone = Guard.Required(timezone, 50, nameof(Timezone)),
            Locale = Guard.Required(locale, 20, nameof(Locale)),
            CreatedAt = timestamp,
            UpdatedAt = timestamp,
            Version = 1
        };
        tenant._statusHistory.Add(new TenantStatusHistory(
            tenantId,
            fromStatus: null,
            TenantStatus.PENDING,
            "Association registration approved",
            changedByAccountId,
            timestamp));
        return tenant;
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
            "Platform subscription payment verified; onboarding provisioning started.",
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
            "Tenant provisioning completed.",
            changedByAccountId: null,
            timestamp));
        return true;
    }

    public bool Suspend(string? reason, Guid changedByAccountId, DateTimeOffset changedAt)
    {
        if (Status == TenantStatus.SUSPENDED)
        {
            return false;
        }

        return Transition(
            TenantStatus.ACTIVE,
            TenantStatus.SUSPENDED,
            reason,
            changedByAccountId,
            changedAt);
    }

    public bool Reactivate(string? reason, Guid changedByAccountId, DateTimeOffset changedAt)
    {
        if (Status == TenantStatus.ACTIVE)
        {
            return false;
        }

        return Transition(
            TenantStatus.SUSPENDED,
            TenantStatus.ACTIVE,
            reason,
            changedByAccountId,
            changedAt);
    }

    public bool StartClosing(string? reason, Guid changedByAccountId, DateTimeOffset changedAt)
    {
        if (Status == TenantStatus.CLOSING)
        {
            return false;
        }

        if (Status is not (TenantStatus.ACTIVE or TenantStatus.SUSPENDED))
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
            Guard.Required(reason, nameof(reason)),
            changedByAccountId,
            timestamp));
        return true;
    }

    public bool Close(string? reason, Guid changedByAccountId, DateTimeOffset changedAt)
    {
        if (Status == TenantStatus.CLOSED)
        {
            return false;
        }

        var changed = Transition(
            TenantStatus.CLOSING,
            TenantStatus.CLOSED,
            reason,
            changedByAccountId,
            changedAt);
        ClosedAt = changedAt.ToUniversalTime();
        return changed;
    }

    private bool Transition(
        TenantStatus requiredStatus,
        TenantStatus nextStatus,
        string? reason,
        Guid changedByAccountId,
        DateTimeOffset changedAt)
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
            Guard.Required(reason, nameof(reason)),
            changedByAccountId,
            timestamp));
        return true;
    }
}
