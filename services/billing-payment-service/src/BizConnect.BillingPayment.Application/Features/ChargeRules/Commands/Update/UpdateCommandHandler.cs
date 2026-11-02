using BizConnect.BillingPayment.Application.Features.ChargeRules;
using MediatR;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Common.BillingConfigurationRules;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Update;
public sealed class UpdateCommandHandler(MediatR.IMediator mediator, IChargeRuleStore storeChargeRuleStore, IBillingActor actor, TimeProvider clock) : IRequestHandler<UpdateCommand, ChargeRuleView>
{
    public Task<ChargeRuleView> Handle(UpdateCommand command, CancellationToken ct)
    {
        var tenantId = command.TenantId;
        var id = command.Id;
        var input = command.Input;
        actor.Association(tenantId);
        Price(input.Amount);
        return storeChargeRuleStore.InTenantTransactionAsync(tenantId, async () =>
        {
            var rule = await mediator.Send(new BizConnect.BillingPayment.Application.Features.ChargeRules.Queries.BillingConfigurationRule.BillingConfigurationRuleQuery(tenantId, id), ct);
            var now = clock.GetUtcNow();
            Require(rule.EffectiveTo is null || rule.EffectiveTo > now, 409, "HISTORICAL_RULE_IMMUTABLE");
            Require(rule.EffectiveFrom > now || rule.Amount == input.Amount, 409, "HISTORICAL_PRICE_IMMUTABLE");
            Require(ConfigurationRules.Period(rule.EffectiveFrom, input.EffectiveTo) && (input.EffectiveTo is null || input.EffectiveTo > now), 400, "INVALID_EFFECTIVE_PERIOD");
            rule.Amount = input.Amount;
            rule.EffectiveTo = input.EffectiveTo?.ToUniversalTime();
            await mediator.Send(new BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.BillingConfigurationNoOverlap.BillingConfigurationNoOverlapCommand(rule), ct);
            await storeChargeRuleStore.SaveAsync(ct);
            return View(rule);
        }, ct);
    }
}
