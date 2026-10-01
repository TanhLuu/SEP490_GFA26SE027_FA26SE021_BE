using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class PlanVersion
{
    private readonly List<PlanVersionFeature> _features = [];
    private readonly List<PlanVersionQuota> _quotas = [];

    private PlanVersion()
    {
    }

    private PlanVersion(
        Guid planVersionId,
        Guid planId,
        int versionNo,
        decimal priceAmount,
        string currency,
        BillingPeriod billingPeriod,
        DateTimeOffset effectiveFrom,
        DateTimeOffset? effectiveTo,
        DateTimeOffset createdAt)
    {
        PlanVersionId = planVersionId;
        PlanId = planId;
        VersionNo = versionNo;
        PriceAmount = priceAmount;
        Currency = currency;
        BillingPeriod = billingPeriod;
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
        CreatedAt = createdAt;
    }

    public Guid PlanVersionId { get; private set; }

    public Guid PlanId { get; private set; }

    public int VersionNo { get; private set; }

    public decimal PriceAmount { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public BillingPeriod BillingPeriod { get; private set; }

    public DateTimeOffset EffectiveFrom { get; private set; }

    public DateTimeOffset? EffectiveTo { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public PlatformPlan Plan { get; private set; } = null!;

    public IReadOnlyCollection<PlanVersionFeature> Features => _features;

    public IReadOnlyCollection<PlanVersionQuota> Quotas => _quotas;

    public static PlanVersion Create(
        Guid planId,
        int versionNo,
        decimal priceAmount,
        string? currency,
        BillingPeriod billingPeriod,
        DateTimeOffset effectiveFrom,
        DateTimeOffset? effectiveTo,
        DateTimeOffset createdAt,
        IEnumerable<(Guid FeatureId, bool IsEnabled)> features,
        IEnumerable<(Guid QuotaId, decimal LimitValue)> quotas)
    {
        Guard.NotEmpty(planId, nameof(PlanId));
        if (versionNo <= 0)
        {
            throw new DomainValidationException("VersionNo must be greater than zero.");
        }

        if (priceAmount < 0)
        {
            throw new DomainValidationException("PriceAmount must not be negative.");
        }

        var normalizedCurrency = Guard.Required(currency, 3, nameof(Currency)).ToUpperInvariant();
        if (normalizedCurrency.Length != 3)
        {
            throw new DomainValidationException("Currency must contain exactly 3 characters.");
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
        if (featureItems.Select(item => item.FeatureId).Distinct().Count() != featureItems.Length)
        {
            throw new DomainValidationException("A feature can appear only once in a PlanVersion.");
        }

        var quotaItems = quotas.ToArray();
        if (quotaItems.Select(item => item.QuotaId).Distinct().Count() != quotaItems.Length)
        {
            throw new DomainValidationException("A quota can appear only once in a PlanVersion.");
        }

        var version = new PlanVersion(
            Guid.NewGuid(),
            planId,
            versionNo,
            priceAmount,
            normalizedCurrency,
            Guard.Defined(billingPeriod, nameof(BillingPeriod)),
            normalizedFrom,
            normalizedTo,
            createdAt.ToUniversalTime());

        version._features.AddRange(featureItems.Select(item =>
            new PlanVersionFeature(version.PlanVersionId, item.FeatureId, item.IsEnabled)));
        version._quotas.AddRange(quotaItems.Select(item =>
            new PlanVersionQuota(version.PlanVersionId, item.QuotaId, item.LimitValue)));

        return version;
    }

    public bool Overlaps(DateTimeOffset effectiveFrom, DateTimeOffset? effectiveTo)
    {
        var candidateFrom = effectiveFrom.ToUniversalTime();
        var candidateTo = effectiveTo?.ToUniversalTime();

        return (!EffectiveTo.HasValue || EffectiveTo.Value > candidateFrom)
            && (!candidateTo.HasValue || EffectiveFrom < candidateTo.Value);
    }

    public void CloseAt(DateTimeOffset effectiveTo)
    {
        if (EffectiveTo.HasValue)
        {
            throw new DomainValidationException("A closed PlanVersion cannot be closed again.");
        }

        var normalizedEffectiveTo = effectiveTo.ToUniversalTime();
        if (normalizedEffectiveTo <= EffectiveFrom)
        {
            throw new DomainValidationException(
                "EffectiveTo must be later than the PlanVersion EffectiveFrom.");
        }

        EffectiveTo = normalizedEffectiveTo;
    }
}
