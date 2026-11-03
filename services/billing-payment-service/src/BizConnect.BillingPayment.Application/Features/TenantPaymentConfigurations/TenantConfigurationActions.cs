using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.PaymentChannels;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;

/// <summary>Loading an association's receiving account and the payment channel it may use.</summary>
public sealed class TenantConfigurationActions(ITenantPaymentConfigurationStore store, IReceivingChannelStore channels)
{
    public async Task<TenantPaymentConfiguration> ConfigurationAsync(Guid tenant, Guid id, CancellationToken ct) =>
        await store.ConfigurationAsync(id, tenant, ct) ?? throw new BillingException(404, "TENANT_CONFIGURATION_NOT_FOUND");

    public async Task<PaymentChannel> ChannelAsync(Guid id, CancellationToken ct)
    {
        var channel = await channels.ChannelByIdAsync(id, ct);
        // Channel status selects the platform gateway; each tenant selects its own merchant configuration.
        Require(channel is not null && ConfigurationRules.SupportedChannel(channel), 400, "TENANT_PAYMENT_CHANNEL_UNSUPPORTED");
        return channel!;
    }
}
