using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class TenantQuotaOverride
{
    private TenantQuotaOverride()
    {
    }

    public Guid OverrideId { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid QuotaId { get; private set; }
    public decimal LimitValue { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public DateTimeOffset EffectiveFrom { get; private set; }
    public DateTimeOffset? EffectiveTo { get; private set; }
    public Guid CreatedByAccountId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Tenant Tenant { get; private set; } = null!;
    public QuotaDefinition Quota { get; private set; } = null!;

    public static TenantQuotaOverride Create(
        Guid tenantId,
        Guid quotaId,
        decimal limitValue,
        string? reason,
        DateTimeOffset effectiveFrom,
        DateTimeOffset? effectiveTo,
        Guid createdByAccountId,
        DateTimeOffset createdAt)
    {
        Guard.NotEmpty(tenantId, nameof(TenantId));
        Guard.NotEmpty(quotaId, nameof(QuotaId));
        Guard.NotEmpty(createdByAccountId, nameof(CreatedByAccountId));
        if (limitValue < 0)
        {
            throw new DomainValidationException("LimitValue must not be negative.");
        }

        var from = effectiveFrom.ToUniversalTime();
        var to = effectiveTo?.ToUniversalTime();
        if (from == default || (to.HasValue && to.Value <= from))
        {
            throw new DomainValidationException(
                "EffectiveFrom is required and EffectiveTo must be later.");
        }

        return new TenantQuotaOverride
        {
            OverrideId = Guid.NewGuid(),
            TenantId = tenantId,
            QuotaId = quotaId,
            LimitValue = limitValue,
            Reason = Guard.Required(reason, nameof(Reason)),
            EffectiveFrom = from,
            EffectiveTo = to,
            CreatedByAccountId = createdByAccountId,
            CreatedAt = createdAt.ToUniversalTime()
        };
    }

    public bool IsEffectiveAt(DateTimeOffset timestamp) =>
        EffectiveFrom <= timestamp.ToUniversalTime()
        && (!EffectiveTo.HasValue || timestamp.ToUniversalTime() < EffectiveTo.Value);

    public bool Overlaps(DateTimeOffset from, DateTimeOffset? to)
    {
        var normalizedFrom = from.ToUniversalTime();
        var normalizedTo = to?.ToUniversalTime();
        return (!EffectiveTo.HasValue || EffectiveTo.Value > normalizedFrom)
            && (!normalizedTo.HasValue || EffectiveFrom < normalizedTo.Value);
    }

    public bool Expire(DateTimeOffset expiredAt)
    {
        var timestamp = expiredAt.ToUniversalTime();
        if (EffectiveTo.HasValue && EffectiveTo.Value <= timestamp)
        {
            return false;
        }

        if (timestamp <= EffectiveFrom)
        {
            throw new DomainValidationException(
                "An override cannot expire before or at its EffectiveFrom.");
        }

        EffectiveTo = timestamp;
        return true;
    }
}
