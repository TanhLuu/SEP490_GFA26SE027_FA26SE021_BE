using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using MediatR;

namespace BizConnect.BillingPayment.Application.Configuration;

// Public checkout metadata only. No merchant IDs, credential references or keys.
public sealed record PlatformPaymentChannelView(bool Available, string? ProviderCode, string? DisplayName);
public sealed record GetPlatformPaymentChannelQuery : IRequest<PlatformPaymentChannelView>;
public sealed class PlatformPaymentChannelReader(IPaymentChannelAdministrationStore store)
    : IRequestHandler<GetPlatformPaymentChannelQuery, PlatformPaymentChannelView>
{
    public async Task<PlatformPaymentChannelView> Handle(GetPlatformPaymentChannelQuery request, CancellationToken ct)
    {
        var active = (await store.ListAsync(ct)).Where(c => c.Status == ActiveStatus.ACTIVE && ConfigurationRules.SupportedChannel(c)).Take(2).ToArray();
        BillingActor.Require(active.Length <= 1, 409, "PAYMENT_CHANNEL_SELECTION_AMBIGUOUS");
        var channel = active.SingleOrDefault();
        return channel is null ? new(false, null, null) : new(true, channel.ProviderCode.ToString(), channel.DisplayName);
    }
}
