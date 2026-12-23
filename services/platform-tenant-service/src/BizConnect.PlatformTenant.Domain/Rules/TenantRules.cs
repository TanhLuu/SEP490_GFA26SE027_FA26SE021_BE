

using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Rules;

public static class TenantRules
{
    public static Tenant CreatePending(
        Guid tenantId,
        string? tenantCode,
        string? legalName,
        Guid changedByAccountId,
        DateTimeOffset createdAt)
    {
        Guard.NotEmpty(tenantId, nameof(Tenant.TenantId));
        Guard.NotEmpty(changedByAccountId, nameof(changedByAccountId));
        var timestamp = createdAt.ToUniversalTime();
        var tenant = new Tenant
        {
            TenantId = tenantId,
            TenantCode = Guard.Required(tenantCode, 50, nameof(Tenant.TenantCode)),
            LegalName = Guard.Required(legalName, 255, nameof(Tenant.LegalName)),
            Status = TenantStatus.PENDING,
            CreatedAt = timestamp,
            UpdatedAt = timestamp,
            Version = 1
        };
        tenant.StatusHistory.Add(TenantStatusHistoryRules.New(
            tenantId,
            fromStatus: null,
            TenantStatus.PENDING,
            changedByAccountId,
            timestamp));
        return tenant;
    }
    /// <summary>Applies a legal name the platform approved on a change request.</summary>
    public static void ChangeLegalName(this Tenant target, string? legalName, DateTimeOffset changedAt)
    {
        target.LegalName = Guard.Required(legalName, 255, nameof(target.LegalName));
        target.UpdatedAt = changedAt.ToUniversalTime();
        target.Version++;
    }
    /// <summary>Applies a tax ID the platform approved on a change request (already normalized and checked).</summary>
    public static void ChangeTaxId(this Tenant target, string taxId, DateTimeOffset changedAt)
    {
        target.TaxId = taxId;
        target.UpdatedAt = changedAt.ToUniversalTime();
        target.Version++;
    }
    /// <summary>The association has finished provisioning and is currently active.</summary>
    public static bool CanManageSubdomain(this Tenant target) => target.Status == TenantStatus.ACTIVE && target.ProvisionedAt is not null && target.ActivatedAt is not null;
    /// <summary>Assigns or clears a normalized portal label after activation.</summary>
    public static bool ChangeSubdomain(this Tenant target, string? subdomain, DateTimeOffset changedAt)
    {
        if (!target.CanManageSubdomain())
            throw new DomainValidationException("Complete association provisioning and activation before assigning a subdomain.");
        if (subdomain is not null && !System.Text.RegularExpressions.Regex.IsMatch(subdomain, "^[a-z0-9](?:[a-z0-9-]{1,61}[a-z0-9])?$"))
        {
            throw new DomainValidationException("Subdomain must be a lowercase DNS label of 3 to 63 characters.");
        }

        if (target.Subdomain == subdomain)
        {
            return false;
        }

        target.Subdomain = subdomain;
        target.UpdatedAt = changedAt.ToUniversalTime();
        target.Version++;
        return true;
    }
    public static bool StartProvisioning(this Tenant target, DateTimeOffset startedAt)
    {
        if (target.Status == TenantStatus.PROVISIONING)
        {
            return false;
        }

        if (target.Status != TenantStatus.PENDING)
        {
            throw new DomainValidationException(
                $"Tenant cannot start provisioning while status is {target.Status}.");
        }

        var timestamp = startedAt.ToUniversalTime();
        target.Status = TenantStatus.PROVISIONING;
        target.UpdatedAt = timestamp;
        target.Version++;
        target.StatusHistory.Add(TenantStatusHistoryRules.New(
            target.TenantId,
            TenantStatus.PENDING,
            TenantStatus.PROVISIONING,
            changedByAccountId: null,
            timestamp));
        return true;
    }
    public static bool Activate(this Tenant target, DateTimeOffset activatedAt)
    {
        if (target.Status == TenantStatus.ACTIVE)
        {
            return false;
        }

        if (target.Status != TenantStatus.PROVISIONING)
        {
            throw new DomainValidationException(
                $"Tenant cannot be activated while status is {target.Status}.");
        }

        var timestamp = activatedAt.ToUniversalTime();
        target.Status = TenantStatus.ACTIVE;
        target.ProvisionedAt = timestamp;
        target.ActivatedAt = timestamp;
        target.UpdatedAt = timestamp;
        target.Version++;
        target.StatusHistory.Add(TenantStatusHistoryRules.New(
            target.TenantId,
            TenantStatus.PROVISIONING,
            TenantStatus.ACTIVE,
            changedByAccountId: null,
            timestamp));
        return true;
    }
    public static bool Suspend(this Tenant target, Guid actor, string reason, DateTimeOffset at) =>
        target.Transition(TenantStatus.ACTIVE, TenantStatus.SUSPENDED, actor, at, SuspensionReason(reason));
    /// <summary>The platform suspends on its own (a missed legal-document deadline); the history records no account.</summary>
    public static bool SuspendAutomatically(this Tenant target, string reason, DateTimeOffset at) =>
        target.Transition(TenantStatus.ACTIVE, TenantStatus.SUSPENDED, null, at, SuspensionReason(reason));
    /// <summary>The platform lifts its own suspension (the documents it asked for are no longer required).</summary>
    public static bool RestoreAutomatically(this Tenant target, string reason, DateTimeOffset at) =>
        target.Transition(TenantStatus.SUSPENDED, TenantStatus.ACTIVE, null, at, SuspensionReason(reason));
    public static bool Restore(this Tenant target, Guid actor, string reason, DateTimeOffset at) =>
        target.Transition(TenantStatus.SUSPENDED, TenantStatus.ACTIVE, actor, at, SuspensionReason(reason));
    /// <summary>The reason as the history stores it; refuses one that no status change would accept.</summary>
    public static string SuspensionReason(string reason)
    {
        var normalized = Guard.Required(reason, 500, nameof(reason));
        if (normalized.Any(char.IsControl)) throw new DomainValidationException("Reason contains invalid characters.");
        return normalized;
    }
    /// <summary>The platform takes over a suspension its legal check raised, so an approved dossier no longer lifts it.</summary>
    public static bool HoldManually(this Tenant target, Guid actor, string reason, DateTimeOffset at) =>
        target.Transition(TenantStatus.SUSPENDED, TenantStatus.SUSPENDED, actor, at, SuspensionReason(reason));
    /// <summary>Records that the administrator's access was sent again; the new version lets IAM apply it.</summary>
    public static bool RecordAccessResend(this Tenant target, Guid actor, string reason, DateTimeOffset at)
    {
        if (target.Status is not (TenantStatus.ACTIVE or TenantStatus.SUSPENDED))
            throw new DomainValidationException("Chỉ gửi lại quyền quản trị khi hiệp hội đang hoạt động hoặc tạm đình chỉ.");
        return target.Transition(target.Status, target.Status, actor, at, SuspensionReason(reason));
    }
    public static void RequireSuspendedForClosing(this Tenant target)
    {
        if (target.Status is not (TenantStatus.SUSPENDED or TenantStatus.CLOSING))
            throw new DomainValidationException("Phải đình chỉ hiệp hội trước khi đóng.");
    }
    /// <summary>
    /// Closes a suspended association (or a CLOSING left by the former two-step flow). Suspending first stops new
    /// activity, so nothing new appears between the closing check and the close.
    /// </summary>
    public static bool Close(this Tenant target, Guid actor, string reason, DateTimeOffset at)
    {
        target.RequireSuspendedForClosing();
        var changed = target.Transition(target.Status, TenantStatus.CLOSED, actor, at, SuspensionReason(reason));
        target.ClosedAt = at.ToUniversalTime();
        return changed;
    }
    /// <summary>Reopens a closed association as suspended; the platform restores it in a separate step. One whose setup
    /// was cancelled never operated and cannot be reopened.</summary>
    public static bool Reopen(this Tenant target, Guid actor, string reason, DateTimeOffset at)
    {
        if (target.IsSetupCancelled())
            throw new DomainValidationException("Hiệp hội đã hủy khởi tạo nên không mở lại được. Hãy tạo hiệp hội mới.");
        var changed = target.Transition(TenantStatus.CLOSED, TenantStatus.SUSPENDED, actor, at, SuspensionReason(reason));
        target.ClosedAt = null;
        return changed;
    }
    /// <summary>Ends the setup of an association that never operated and frees its tax ID for a new one.</summary>
    public static bool CancelSetup(this Tenant target, Guid actor, string reason, DateTimeOffset at)
    {
        if (target.Status != TenantStatus.PENDING)
            throw new DomainValidationException("Chỉ hủy khởi tạo khi hiệp hội còn chờ kích hoạt.");
        var changed = target.Transition(TenantStatus.PENDING, TenantStatus.CLOSED, actor, at, SuspensionReason(reason));
        target.ClosedAt = at.ToUniversalTime();
        target.TaxId = null;
        return changed;
    }
    /// <summary>Closed without ever having operated.</summary>
    public static bool IsSetupCancelled(this Tenant target) => target.Status == TenantStatus.CLOSED && target.ActivatedAt is null;
    private static bool Transition(this Tenant target, 
        TenantStatus requiredStatus,
        TenantStatus nextStatus,
        Guid? changedByAccountId,
        DateTimeOffset changedAt,
        string? reason = null)
    {
        if (target.Status != requiredStatus)
        {
            throw new DomainValidationException(
                $"Tenant cannot transition from {target.Status} to {nextStatus}.");
        }

        var timestamp = changedAt.ToUniversalTime();
        // Null only for the platform acting by itself; a person is always a real account.
        if (changedByAccountId is { } actor)
            Guard.NotEmpty(actor, nameof(changedByAccountId));
        target.Status = nextStatus;
        target.UpdatedAt = timestamp;
        target.Version++;
        target.StatusHistory.Add(TenantStatusHistoryRules.New(
            target.TenantId,
            requiredStatus,
            nextStatus,
            changedByAccountId,
            timestamp, reason));
        return true;
    }
}
