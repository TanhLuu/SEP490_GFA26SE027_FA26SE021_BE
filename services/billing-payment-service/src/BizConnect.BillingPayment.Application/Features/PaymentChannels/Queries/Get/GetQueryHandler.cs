using BizConnect.BillingPayment.Application.Features.PaymentChannels;
using MediatR;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Common.BillingConfigurationRules;

namespace BizConnect.BillingPayment.Application.Features.PaymentChannels.Queries.Get;
public sealed class GetQueryHandler(IReceivingChannelStore storeReceivingChannelStore, IBillingActor actor) : IRequestHandler<GetQuery, PaymentChannelView>
{
    public async Task<PaymentChannelView> Handle(GetQuery command, CancellationToken ct)
    {
        actor.ChannelReader();
        var channel = await storeReceivingChannelStore.CanonicalChannelAsync(ct) ?? throw new BillingException(404, "PAYMENT_CHANNEL_NOT_CONFIGURED");
        return new(channel.PaymentChannelId, channel.Code, channel.ProviderCode, channel.ChannelType, channel.DisplayName, channel.Status);
    }
}
