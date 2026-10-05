using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class TenantStatusHistory
{
    private TenantStatusHistory()
    {
    }

    internal TenantStatusHistory(
        Guid tenantId,
        TenantStatus? fromStatus,
        TenantStatus toStatus,
        string? reason,
        Guid? changedByAccountId,
        DateTimeOffset changedAt)
    {
        Guard.NotEmpty(tenantId, nameof(TenantId));
        if (changedByAccountId.HasValue)
        {
            Guard.NotEmpty(changedByAccountId.Value, nameof(ChangedByAccountId));
        }

        HistoryId = Guid.NewGuid();
        TenantId = tenantId;
        FromStatus = fromStatus;
        ToStatus = Guard.Defined(toStatus, nameof(ToStatus));
        Reason = Guard.Optional(reason);
        ChangedByAccountId = changedByAccountId;
        ChangedAt = changedAt.ToUniversalTime();
    }

    public Guid HistoryId { get; private set; }

    public Guid TenantId { get; private set; }

    public TenantStatus? FromStatus { get; private set; }

    public TenantStatus ToStatus { get; private set; }

    public string? Reason { get; private set; }

    public Guid? ChangedByAccountId { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    public Tenant Tenant { get; private set; } = null!;
}
