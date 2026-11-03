
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class TenantStatusHistory
{
    public Guid HistoryId { get; set; }
    public Guid TenantId { get; set; }
    public TenantStatus? FromStatus { get; set; }
    public TenantStatus ToStatus { get; set; }
    public Guid? ChangedByAccountId { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
    public string? Reason { get; set; }
    public string? IpAddress { get; set; }
    public Tenant Tenant { get; set; } = null!;
}
