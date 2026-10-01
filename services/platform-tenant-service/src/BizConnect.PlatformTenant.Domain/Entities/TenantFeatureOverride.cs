using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class TenantFeatureOverride
{
    private TenantFeatureOverride()
    {
    }

    public Guid OverrideId { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid FeatureId { get; private set; }
    public bool IsEnabled { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public DateTimeOffset EffectiveFrom { get; private set; }
    public DateTimeOffset? EffectiveTo { get; private set; }
    public Guid CreatedByAccountId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Tenant Tenant { get; private set; } = null!;
    public FeatureDefinition Feature { get; private set; } = null!;

    public static TenantFeatureOverride Create(
        Guid tenantId,
        Guid featureId,
        bool isEnabled,
        string? reason,
        DateTimeOffset effectiveFrom,
        DateTimeOffset? effectiveTo,
        Guid createdByAccountId,
        DateTimeOffset createdAt)
    {
        Guard.NotEmpty(tenantId, nameof(TenantId));
        Guard.NotEmpty(featureId, nameof(FeatureId));
        Guard.NotEmpty(createdByAccountId, nameof(CreatedByAccountId));
        var from = effectiveFrom.ToUniversalTime();
        var to = effectiveTo?.ToUniversalTime();
        ValidatePeriod(from, to);
        return new TenantFeatureOverride
        {
            OverrideId = Guid.NewGuid(),
            TenantId = tenantId,
            FeatureId = featureId,
            IsEnabled = isEnabled,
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

    private static void ValidatePeriod(DateTimeOffset from, DateTimeOffset? to)
    {
        if (from == default)
        {
            throw new DomainValidationException("EffectiveFrom is required.");
        }

        if (to.HasValue && to.Value <= from)
        {
            throw new DomainValidationException("EffectiveTo must be later than EffectiveFrom.");
        }
    }
}
