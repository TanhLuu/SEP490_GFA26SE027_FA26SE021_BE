
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Rules;

public static class TenantStatusHistoryRules
{
    internal static TenantStatusHistory New(
        Guid tenantId,
        TenantStatus? fromStatus,
        TenantStatus toStatus,
        Guid? changedByAccountId,
        DateTimeOffset changedAt,
        string? reason = null)
    {
        var created = new TenantStatusHistory();
        created.InitializeNew(tenantId, fromStatus, toStatus, changedByAccountId, changedAt, reason);
        return created;
    }
    private static void InitializeNew(this TenantStatusHistory tenantStatusHistory, 
        Guid tenantId,
        TenantStatus? fromStatus,
        TenantStatus toStatus,
        Guid? changedByAccountId,
        DateTimeOffset changedAt,
        string? reason = null)
    {
        Guard.NotEmpty(tenantId, nameof(tenantStatusHistory.TenantId));
        if (changedByAccountId.HasValue)
        {
            Guard.NotEmpty(changedByAccountId.Value, nameof(tenantStatusHistory.ChangedByAccountId));
        }

        tenantStatusHistory.HistoryId = Guid.NewGuid();
        tenantStatusHistory.TenantId = tenantId;
        tenantStatusHistory.FromStatus = fromStatus;
        tenantStatusHistory.ToStatus = Guard.Defined(toStatus, nameof(tenantStatusHistory.ToStatus));
        tenantStatusHistory.ChangedByAccountId = changedByAccountId;
        tenantStatusHistory.ChangedAt = changedAt.ToUniversalTime();
        tenantStatusHistory.Reason = Guard.Optional(reason, 500, nameof(tenantStatusHistory.Reason));
    }
    public static void CaptureIpAddress(this TenantStatusHistory tenantStatusHistory, string? value)
    {
        if (tenantStatusHistory.IpAddress is not null || value is null) return;
        if (!System.Net.IPAddress.TryParse(value, out var address))
            throw new ArgumentException("Invalid originating IP address.", nameof(value));
        tenantStatusHistory.IpAddress = address.IsIPv4MappedToIPv6 ? address.MapToIPv4().ToString() : address.ToString();
    }
}
