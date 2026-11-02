using BizConnect.BillingPayment.Application.Features.PaymentChannels;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using MediatR;
using static BizConnect.BillingPayment.Application.Common.BillingConfigurationRules;

namespace BizConnect.BillingPayment.Application.Features.PaymentChannels.Commands.BillingConfigurationTenantChannel;
public sealed class BillingConfigurationTenantChannelCommandHandler(IReceivingChannelStore storeReceivingChannelStore) : IRequestHandler<BillingConfigurationTenantChannelCommand, PaymentChannel>
{
    public async Task<PaymentChannel> Handle(BillingConfigurationTenantChannelCommand command, CancellationToken ct)
    {
        var id = command.id;
        var channel = await storeReceivingChannelStore.ChannelByIdAsync(id, ct);
        // Channel status selects the platform gateway; each tenant selects its own merchant configuration.
        Require(channel is not null && ConfigurationRules.SupportedChannel(channel), 400, "TENANT_PAYMENT_CHANNEL_UNSUPPORTED");
        return channel!;
    }
}
