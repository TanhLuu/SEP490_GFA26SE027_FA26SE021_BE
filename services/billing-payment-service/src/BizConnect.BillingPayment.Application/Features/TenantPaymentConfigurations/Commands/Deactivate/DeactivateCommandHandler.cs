using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using MediatR;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Common.BillingConfigurationRules;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Deactivate;
public sealed class DeactivateCommandHandler(MediatR.IMediator mediator, ITenantPaymentConfigurationStore storeTenantPaymentConfigurationStore, IBillingActor actor, TimeProvider clock, IMerchantReadiness? readiness = null) : IRequestHandler<DeactivateCommand, TenantConfigurationView>
{
    public Task<TenantConfigurationView> Handle(DeactivateCommand command, CancellationToken ct)
    {
        var tenantId = command.TenantId;
        var id = command.Id;
        var active = command.Active;
        actor.Association(tenantId);
        return storeTenantPaymentConfigurationStore.InTenantTransactionAsync(tenantId, async () =>
        {
            var c = await mediator.Send(new BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Queries.BillingConfigurationConfiguration.BillingConfigurationConfigurationQuery(tenantId, id), ct);
            if (active)
            {
                var channel = await mediator.Send(new BizConnect.BillingPayment.Application.Features.PaymentChannels.Commands.BillingConfigurationTenantChannel.BillingConfigurationTenantChannelCommand(c.PaymentChannelId), ct);
                if (readiness is not null)
                    await readiness.TenantAsync(c, channel.ProviderCode, ct);
            }

            c.Status = active ? ActiveStatus.ACTIVE : ActiveStatus.INACTIVE;
            if (!active)
                c.IsDefault = false;
            c.UpdatedAt = clock.GetUtcNow();
            await storeTenantPaymentConfigurationStore.SaveAsync(ct);
            return View(c);
        }, ct);
    }
}
