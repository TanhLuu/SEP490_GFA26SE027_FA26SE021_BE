using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentDestinationProvider;
public sealed class PaymentDestinationProviderQueryHandler(IPaymentConfigurationStore storePaymentConfigurationStore) : IRequestHandler<PaymentDestinationProviderQuery, PaymentProvider>
{
    public async Task<PaymentProvider> Handle(PaymentDestinationProviderQuery command, CancellationToken ct)
    {
        var intent = command.intent;
        return (await storePaymentConfigurationStore.ChannelByIdAsync(intent.PaymentChannelId, ct))?.ProviderCode ?? throw new BillingException(422, "PAYMENT_CHANNEL_UNAVAILABLE");
    }
}
