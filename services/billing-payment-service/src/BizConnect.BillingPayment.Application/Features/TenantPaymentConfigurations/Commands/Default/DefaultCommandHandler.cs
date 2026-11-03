using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using MediatR;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Common.BillingConfigurationRules;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Default;
public sealed class DefaultCommandHandler(MediatR.IMediator mediator, ITenantPaymentConfigurationStore storeTenantPaymentConfigurationStore, IBillingActor actor, TimeProvider clock, IMerchantReadiness? readiness = null) : IRequestHandler<DefaultCommand, TenantConfigurationView>
{
    public Task<TenantConfigurationView> Handle(DefaultCommand command, CancellationToken ct)
    {
        var tenantId = command.TenantId;
        var id = command.Id;
        actor.Association(tenantId);
        return storeTenantPaymentConfigurationStore.InTenantTransactionAsync(tenantId, async () =>
        {
            var c = await mediator.Send(new BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Queries.BillingConfigurationConfiguration.BillingConfigurationConfigurationQuery(tenantId, id), ct);
            var channel = await mediator.Send(new BizConnect.BillingPayment.Application.Features.PaymentChannels.Commands.BillingConfigurationTenantChannel.BillingConfigurationTenantChannelCommand(c.PaymentChannelId), ct);
            Require(c.Status == ActiveStatus.ACTIVE, 409, "DEFAULT_CONFIGURATION_NOT_ACTIVE");
            if (readiness is not null)
                await readiness.TenantAsync(c, channel.ProviderCode, ct);
            // The tenant lock serializes switches across providers, not just within one channel.
            foreach (var previous in await storeTenantPaymentConfigurationStore.DefaultsAsync(tenantId, ct))
            {
                previous.IsDefault = false;
                previous.UpdatedAt = clock.GetUtcNow();
            }

            // Flush old defaults before setting the new one: PostgreSQL partial uniqueness is immediate.
            // Both saves commit atomically; failure restores the previous default.
            await storeTenantPaymentConfigurationStore.SaveAsync(ct);
            c.IsDefault = true;
            c.UpdatedAt = clock.GetUtcNow();
            await storeTenantPaymentConfigurationStore.SaveAsync(ct);
            return View(c);
        }, ct);
    }
}
