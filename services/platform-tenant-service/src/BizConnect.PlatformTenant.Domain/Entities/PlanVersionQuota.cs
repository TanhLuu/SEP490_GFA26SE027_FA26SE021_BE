using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class PlanVersionQuota
{
    private PlanVersionQuota()
    {
    }

    internal PlanVersionQuota(Guid planVersionId, Guid quotaId, decimal limitValue)
    {
        Guard.NotEmpty(planVersionId, nameof(PlanVersionId));
        Guard.NotEmpty(quotaId, nameof(QuotaId));
        if (limitValue < 0)
        {
            throw new DomainValidationException("LimitValue must not be negative.");
        }

        PlanVersionId = planVersionId;
        QuotaId = quotaId;
        LimitValue = limitValue;
    }

    public Guid PlanVersionId { get; private set; }

    public Guid QuotaId { get; private set; }

    public decimal LimitValue { get; private set; }

    public PlanVersion PlanVersion { get; private set; } = null!;

    public QuotaDefinition Quota { get; private set; } = null!;
}
