
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class TenantSubscription
{
    public Guid SubscriptionId { get; set; }
    public Guid TenantId { get; set; }
    public Guid PlanVersionId { get; set; }
    public TenantSubscriptionStatus Status { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public Guid? BillingInvoiceId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
    public SubscriptionOperation Operation { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public Tenant Tenant { get; set; } = null!;
    public PlanVersion PlanVersion { get; set; } = null!;
}
