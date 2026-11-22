

using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Domain.Rules;

public static class PlanVersionQuotaRules
{
    internal static PlanVersionQuota New(Guid planVersionId, Guid quotaId, decimal limitValue)
    {
        var created = new PlanVersionQuota();
        created.InitializeNew(planVersionId, quotaId, limitValue);
        return created;
    }
    private static void InitializeNew(this PlanVersionQuota planVersionQuota, Guid planVersionId, Guid quotaId, decimal limitValue)
    {
        Guard.NotEmpty(planVersionId, nameof(planVersionQuota.PlanVersionId));
        Guard.NotEmpty(quotaId, nameof(planVersionQuota.QuotaId));
        if (limitValue < 0)
        {
            throw new DomainValidationException("LimitValue must not be negative.");
        }

        planVersionQuota.PlanVersionId = planVersionId;
        planVersionQuota.QuotaId = quotaId;
        planVersionQuota.LimitValue = limitValue;
    }
}
