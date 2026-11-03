using BizConnect.BillingPayment.Application.Features.ChargeRules;
using BizConnect.BillingPayment.Application.Features.ChargeRules;
using MediatR;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Common.BillingConfigurationRules;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Activate;
public sealed class ActivateCommandHandler(ChargeRuleActions rules, IChargeRuleStore storeChargeRuleStore, IBillingActor actor, TimeProvider clock) : IRequestHandler<ActivateCommand, ChargeRuleView>
{
    public Task<ChargeRuleView> Handle(ActivateCommand command, CancellationToken ct)
    {
        var tenantId = command.TenantId;
        var id = command.Id;
        var active = command.Active;
        actor.Association(tenantId);
        return storeChargeRuleStore.InTenantTransactionAsync(tenantId, async () =>
        {
            var rule = await rules.RuleAsync(tenantId, id, ct);
            if (active)
                Require(rule.EffectiveTo is null || rule.EffectiveTo > clock.GetUtcNow(), 409, "HISTORICAL_RULE_IMMUTABLE");
            rule.Status = active ? ActiveStatus.ACTIVE : ActiveStatus.INACTIVE;
            await rules.EnsureNoOverlapAsync(rule, ct);
            await storeChargeRuleStore.SaveAsync(ct);
            return View(rule);
        }, ct);
    }
}
