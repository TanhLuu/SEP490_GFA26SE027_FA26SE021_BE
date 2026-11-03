using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules;

/// <summary>Loading a tenant's charge rule and keeping active rules of one fee from overlapping in time.</summary>
public sealed class ChargeRuleActions(IChargeRuleStore store)
{
    public async Task<ChargeRule> RuleAsync(Guid tenant, Guid id, CancellationToken ct) =>
        await store.RuleAsync(id, tenant, ct) ?? throw new BillingException(404, "CHARGE_RULE_NOT_FOUND");

    public async Task EnsureNoOverlapAsync(ChargeRule rule, CancellationToken ct)
    {
        if (rule.Status != ActiveStatus.ACTIVE)
            return;
        var family = await store.RuleFamilyAsync(rule.TenantId, rule.ChargeType, rule.SourceRefId, ct);
        Require(!family.Any(other => other.ChargeRuleId != rule.ChargeRuleId && other.Status == ActiveStatus.ACTIVE && ConfigurationRules.Overlaps(rule.EffectiveFrom, rule.EffectiveTo, other.EffectiveFrom, other.EffectiveTo)), 409, "ACTIVE_CHARGE_PERIOD_OVERLAP");
    }
}
