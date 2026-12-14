
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class Tenant
{
    public Guid TenantId { get; set; }
    public string TenantCode { get; set; } = string.Empty;
    public string LegalName { get; set; } = string.Empty;
    /// <summary>Tax ID: 10 digits, or 0123456789-001 for a dependent unit. Empty for associations created before it was collected.</summary>
    public string? TaxId { get; set; }
    public TenantStatus Status { get; set; }
    public DateTimeOffset? ProvisionedAt { get; set; }
    public DateTimeOffset? ActivatedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
    /// <summary>DNS label of the association's portal (for example `hoabinh` in `hoabinh.bizconnect.vn`); null = none.</summary>
    public string? Subdomain { get; set; }
    public TenantProfile? Profile { get; set; }
    public TenantBranding? Branding { get; set; }
    public List<TenantStatusHistory> StatusHistory { get; set; } = [];
    public List<TenantSubscription> Subscriptions { get; set; } = [];
}
