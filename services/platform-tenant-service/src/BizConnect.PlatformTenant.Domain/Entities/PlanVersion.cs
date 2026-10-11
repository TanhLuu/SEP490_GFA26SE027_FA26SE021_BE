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
        BillingPeriod billingPeriod,
        DateTimeOffset effectiveFrom,
        DateTimeOffset? effectiveTo,
        DateTimeOffset createdAt)
    {
        PlanVersionId = planVersionId;
        PlanId = planId;
        VersionNo = versionNo;
        PriceAmount = priceAmount;
        BillingPeriod = billingPeriod;
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
        CreatedAt = createdAt;
    }

    public Guid PlanVersionId { get; private set; }

    public Guid PlanId { get; private set; }

    public int VersionNo { get; private set; }

    public decimal PriceAmount { get; private set; }

    public BillingPeriod BillingPeriod { get; private set; }

    public DateTimeOffset EffectiveFrom { get; private set; }

    public DateTimeOffset? EffectiveTo { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public PlatformPlan Plan { get; private set; } = null!;

    public IReadOnlyCollection<PlanVersionFeature> Features => _features;

    public IReadOnlyCollection<PlanVersionQuota> Quotas => _quotas;

    // NULL marks a legacy purchased version; [] is an explicit policy with no models.
    public string? AiModelPolicyJson { get; private set; }
    public IReadOnlyList<PlanAiModel>? AiModels => AiModelPolicyJson is null ? null
        : System.Text.Json.JsonSerializer.Deserialize<PlanAiModel[]>(AiModelPolicyJson)!;

    public static PlanVersion Create(
        Guid planId,
        int versionNo,
        decimal priceAmount,
        BillingPeriod billingPeriod,
        DateTimeOffset effectiveFrom,
        DateTimeOffset? effectiveTo,
        DateTimeOffset createdAt,
        IEnumerable<Guid> features,
        IEnumerable<(Guid QuotaId, decimal LimitValue)> quotas, IEnumerable<PlanAiModel>? aiModels = null)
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

        var version = new PlanVersion(
            Guid.NewGuid(),
            planId,
            versionNo,
            priceAmount,
            Guard.Defined(billingPeriod, nameof(BillingPeriod)),
            normalizedFrom,
            normalizedTo,
            createdAt.ToUniversalTime());

        version._features.AddRange(featureItems.Select(item =>
            new PlanVersionFeature(version.PlanVersionId, item)));
        version._quotas.AddRange(quotaItems.Select(item =>
            new PlanVersionQuota(version.PlanVersionId, item.QuotaId, item.LimitValue)));

        if (aiModels is not null)
        {
            var models = aiModels.ToArray();
            if (models.Length > 8 || models.Distinct().Count() != models.Length || models.Any(m => m is null ||
                !System.Text.RegularExpressions.Regex.IsMatch(m.ProviderCode ?? "", "^[A-Za-z0-9._:-]{1,64}$") ||
                !System.Text.RegularExpressions.Regex.IsMatch(m.ModelCode ?? "", "^[A-Za-z0-9._:-]{1,64}$")))
                throw new DomainValidationException("Choose up to eight distinct AI model references.");
            version.AiModelPolicyJson = System.Text.Json.JsonSerializer.Serialize(models);
        }
        return version;
    }

    public bool Overlaps(DateTimeOffset effectiveFrom, DateTimeOffset? effectiveTo)
    {
        var candidateFrom = effectiveFrom.ToUniversalTime();
        var candidateTo = effectiveTo?.ToUniversalTime();

        return (!EffectiveTo.HasValue || EffectiveTo.Value > candidateFrom)
            && (!candidateTo.HasValue || EffectiveFrom < candidateTo.Value);
    }

    public void AssignNewVersionNumber(int number)
    {
        if (number <= 0) throw new DomainValidationException("VersionNo must be greater than zero.");
        VersionNo = number;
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

    // Only the sale window changes. Subscription StartsAt/EndsAt and purchased benefits stay intact.
    public void SupersedeAt(DateTimeOffset at)
    {
        var boundary = at.ToUniversalTime();
        if (boundary <= EffectiveFrom)
            throw new DomainValidationException("A successor must start after the existing configuration.");
        if (EffectiveTo is null || boundary < EffectiveTo) EffectiveTo = boundary;
    }
}
