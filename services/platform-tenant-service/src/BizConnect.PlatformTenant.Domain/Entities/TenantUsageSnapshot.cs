using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class TenantUsageSnapshot
{
    private TenantUsageSnapshot()
    {
    }

    public Guid UsageSnapshotId { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid QuotaId { get; private set; }
    public decimal UsageValue { get; private set; }
    public DateTimeOffset PeriodStart { get; private set; }
    public DateTimeOffset PeriodEnd { get; private set; }
    public DateTimeOffset CapturedAt { get; private set; }
    public Tenant Tenant { get; private set; } = null!;
    public QuotaDefinition Quota { get; private set; } = null!;

    public static TenantUsageSnapshot Create(
        Guid tenantId,
        Guid quotaId,
        decimal usageValue,
        DateTimeOffset periodStart,
        DateTimeOffset periodEnd,
        DateTimeOffset capturedAt)
    {
        Guard.NotEmpty(tenantId, nameof(TenantId));
        Guard.NotEmpty(quotaId, nameof(QuotaId));
        if (usageValue < 0)
        {
            throw new DomainValidationException("UsageValue must not be negative.");
        }

        var start = periodStart.ToUniversalTime();
        var end = periodEnd.ToUniversalTime();
        if (end <= start)
        {
            throw new DomainValidationException("PeriodEnd must be later than PeriodStart.");
        }

        if (capturedAt == default)
        {
            throw new DomainValidationException("CapturedAt is required.");
        }

        return new TenantUsageSnapshot
        {
            UsageSnapshotId = Guid.NewGuid(),
            TenantId = tenantId,
            QuotaId = quotaId,
            UsageValue = usageValue,
            PeriodStart = start,
            PeriodEnd = end,
            CapturedAt = capturedAt.ToUniversalTime()
        };
    }
}
