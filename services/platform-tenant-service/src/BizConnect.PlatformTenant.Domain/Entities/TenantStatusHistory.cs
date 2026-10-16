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
        Guid? changedByAccountId,
        DateTimeOffset changedAt,
        string? reason = null)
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
        ChangedByAccountId = changedByAccountId;
        ChangedAt = changedAt.ToUniversalTime();
        Reason = Guard.Optional(reason, 500, nameof(Reason));
    }

    public Guid HistoryId { get; private set; }

    public Guid TenantId { get; private set; }

    public TenantStatus? FromStatus { get; private set; }

    public TenantStatus ToStatus { get; private set; }

    public Guid? ChangedByAccountId { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    public string? Reason { get; private set; }

    public string? IpAddress { get; private set; }

    public void CaptureIpAddress(string? value)
    {
        if (IpAddress is not null || value is null) return;
        if (!System.Net.IPAddress.TryParse(value, out var address))
            throw new ArgumentException("Invalid originating IP address.", nameof(value));
        IpAddress = address.IsIPv4MappedToIPv6 ? address.MapToIPv4().ToString() : address.ToString();
    }

    public Tenant Tenant { get; private set; } = null!;
}
