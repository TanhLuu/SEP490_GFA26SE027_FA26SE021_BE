using BizConnect.BillingPayment.Application.Features.ChargeRules;
using MediatR;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Common.BillingConfigurationRules;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Create;
public sealed class CreateCommandHandler(MediatR.IMediator mediator, IChargeRuleStore storeChargeRuleStore, IBillingActor actor, TimeProvider clock) : IRequestHandler<CreateCommand, ChargeRuleView>
{
    public Task<ChargeRuleView> Handle(CreateCommand command, CancellationToken ct)
    {
        var input = command.Input;
        actor.Association(input.TenantId);
        Require(input.SourceRefId != Guid.Empty && Enum.IsDefined(input.ChargeType) && Enum.IsDefined(input.BillingCycle), 400, "INVALID_CHARGE_RULE");
        Price(input.Amount);
        Require(ConfigurationRules.Period(input.EffectiveFrom, input.EffectiveTo), 400, "INVALID_EFFECTIVE_PERIOD");
        return storeChargeRuleStore.InTenantTransactionAsync(input.TenantId, async () =>
        {
            var rule = new ChargeRule
            {
                ChargeRuleId = Guid.NewGuid(),
                TenantId = input.TenantId,
                ChargeType = input.ChargeType,
                SourceRefId = input.SourceRefId,
                Amount = input.Amount,
                BillingCycle = input.BillingCycle,
                EffectiveFrom = input.EffectiveFrom.ToUniversalTime(),
                EffectiveTo = input.EffectiveTo?.ToUniversalTime(),
                Status = ActiveStatus.ACTIVE,
                CreatedAt = clock.GetUtcNow()
            };
            await mediator.Send(new BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.BillingConfigurationNoOverlap.BillingConfigurationNoOverlapCommand(rule), ct);
            storeChargeRuleStore.AddRule(rule);
            await storeChargeRuleStore.SaveAsync(ct);
            return View(rule);
        }, ct);
    }
}
