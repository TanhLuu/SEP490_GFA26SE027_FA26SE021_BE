

using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Rules;

public static class PlanVersionRules
{
    private static PlanVersion New(
        Guid planVersionId,
        Guid planId,
        int versionNo,
        decimal priceAmount,
        BillingPeriod billingPeriod,
        DateTimeOffset effectiveFrom,
        DateTimeOffset? effectiveTo,
        DateTimeOffset createdAt)
    {
        var created = new PlanVersion();
        created.InitializeNew(planVersionId, planId, versionNo, priceAmount, billingPeriod, effectiveFrom, effectiveTo, createdAt);
        return created;
    }
    private static void InitializeNew(this PlanVersion planVersion, 
        Guid planVersionId,
        Guid planId,
        int versionNo,
        decimal priceAmount,
        BillingPeriod billingPeriod,
        DateTimeOffset effectiveFrom,
        DateTimeOffset? effectiveTo,
        DateTimeOffset createdAt)
    {
        planVersion.PlanVersionId = planVersionId;
        planVersion.PlanId = planId;
        planVersion.VersionNo = versionNo;
        planVersion.PriceAmount = priceAmount;
        planVersion.BillingPeriod = billingPeriod;
        planVersion.EffectiveFrom = effectiveFrom;
        planVersion.EffectiveTo = effectiveTo;
        planVersion.CreatedAt = createdAt;
    }
    public static PlanVersion Create(
        Guid planId,
        int versionNo,
        decimal priceAmount,
        BillingPeriod billingPeriod,
        DateTimeOffset effectiveFrom,
        DateTimeOffset? effectiveTo,
        DateTimeOffset createdAt,
        IEnumerable<Guid> features,
        IEnumerable<(Guid QuotaId, decimal LimitValue)> quotas)
    {
        Guard.NotEmpty(planId, nameof(PlanVersion.PlanId));
        if (versionNo <= 0)
        {
            throw new DomainValidationException("VersionNo must be greater than zero.");
        }

        if (priceAmount < 0)
        {
            throw new DomainValidationException("PriceAmount must not be negative.");
        }

        if (effectiveFrom == default)
        {
            throw new DomainValidationException("EffectiveFrom is required.");
        }

        var normalizedFrom = effectiveFrom.ToUniversalTime();
        var normalizedTo = effectiveTo?.ToUniversalTime();
        if (normalizedTo.HasValue && normalizedTo.Value <= normalizedFrom)
        {
            throw new DomainValidationException("EffectiveTo must be later than EffectiveFrom.");
        }

        var featureItems = features.ToArray();
        if (featureItems.Distinct().Count() != featureItems.Length)
        {
            throw new DomainValidationException("A feature can appear only once in a PlanVersion.");
        }

        var quotaItems = quotas.ToArray();
        if (quotaItems.Select(item => item.QuotaId).Distinct().Count() != quotaItems.Length)
        {
            throw new DomainValidationException("A quota can appear only once in a PlanVersion.");
        }

        var version = PlanVersionRules.New(
            Guid.NewGuid(),
            planId,
            versionNo,
            priceAmount,
            Guard.Defined(billingPeriod, nameof(PlanVersion.BillingPeriod)),
            normalizedFrom,
            normalizedTo,
            createdAt.ToUniversalTime());

        version.Features.AddRange(featureItems.Select(item =>
            PlanVersionFeatureRules.New(version.PlanVersionId, item)));
        version.Quotas.AddRange(quotaItems.Select(item =>
            PlanVersionQuotaRules.New(version.PlanVersionId, item.QuotaId, item.LimitValue)));
        return version;
    }
    // Only the sale window changes. Subscription StartsAt/EndsAt and purchased benefits stay intact.
    public static void SupersedeAt(this PlanVersion planVersion, DateTimeOffset at)
    {
        var boundary = at.ToUniversalTime();
        if (boundary <= planVersion.EffectiveFrom)
            throw new DomainValidationException("A successor must start after the existing configuration.");
        if (planVersion.EffectiveTo is null || boundary < planVersion.EffectiveTo) planVersion.EffectiveTo = boundary;
    }
}
