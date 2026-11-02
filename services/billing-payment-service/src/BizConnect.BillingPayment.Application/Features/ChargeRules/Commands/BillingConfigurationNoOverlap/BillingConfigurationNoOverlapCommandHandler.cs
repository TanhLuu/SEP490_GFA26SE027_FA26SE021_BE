using BizConnect.BillingPayment.Application.Features.ChargeRules;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using MediatR;
using static BizConnect.BillingPayment.Application.Common.BillingConfigurationRules;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.BillingConfigurationNoOverlap;
public sealed class BillingConfigurationNoOverlapCommandHandler(IChargeRuleStore storeChargeRuleStore) : IRequestHandler<BillingConfigurationNoOverlapCommand, MediatR.Unit>
{
    public async Task<MediatR.Unit> Handle(BillingConfigurationNoOverlapCommand command, CancellationToken ct)
    {
        var rule = command.rule;
        if (rule.Status != ActiveStatus.ACTIVE)
            return MediatR.Unit.Value;
        var family = await storeChargeRuleStore.RuleFamilyAsync(rule.TenantId, rule.ChargeType, rule.SourceRefId, ct);
        Require(!family.Any(other => other.ChargeRuleId != rule.ChargeRuleId && other.Status == ActiveStatus.ACTIVE && ConfigurationRules.Overlaps(rule.EffectiveFrom, rule.EffectiveTo, other.EffectiveFrom, other.EffectiveTo)), 409, "ACTIVE_CHARGE_PERIOD_OVERLAP");
        return MediatR.Unit.Value;
    }
}
