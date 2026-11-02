using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using MediatR;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Common.BillingConfigurationRules;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Create;
public sealed class CreateCommandHandler(MediatR.IMediator mediator, ITenantPaymentConfigurationStore storeTenantPaymentConfigurationStore, IBillingActor actor, TimeProvider clock) : IRequestHandler<CreateCommand, TenantConfigurationView>
{
    public Task<TenantConfigurationView> Handle(CreateCommand command, CancellationToken ct)
    {
        var input = command.Input;
        actor.Association(input.TenantId);
        Require(input.DestinationType == DestinationType.MERCHANT_ACCOUNT, 400, "INVALID_DESTINATION_TYPE");
        Metadata(input.DestinationReference, input.SecretReference, input.VerificationMethod);
        return storeTenantPaymentConfigurationStore.InTenantTransactionAsync(input.TenantId, async () =>
        {
            var channel = await mediator.Send(new BizConnect.BillingPayment.Application.Features.PaymentChannels.Commands.BillingConfigurationTenantChannel.BillingConfigurationTenantChannelCommand(input.PaymentChannelId), ct);
            var now = clock.GetUtcNow();
            var c = new TenantPaymentConfiguration
            {
                TenantPaymentConfigurationId = Guid.NewGuid(),
                TenantId = input.TenantId,
                PaymentChannelId = channel.PaymentChannelId,
                DestinationType = DestinationType.MERCHANT_ACCOUNT,
                DestinationReference = input.DestinationReference,
                SecretReference = input.SecretReference,
                VerificationMethod = input.VerificationMethod,
                IsDefault = false,
                Status = ActiveStatus.INACTIVE,
                CreatedAt = now,
                UpdatedAt = now
            };
            storeTenantPaymentConfigurationStore.AddConfiguration(c);
            await storeTenantPaymentConfigurationStore.SaveAsync(ct);
            return View(c);
        }, ct);
    }
}
