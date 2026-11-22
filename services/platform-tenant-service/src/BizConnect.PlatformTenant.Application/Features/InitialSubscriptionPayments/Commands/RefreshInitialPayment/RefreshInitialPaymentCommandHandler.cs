using MediatR;
using System.Text.Json;

using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.RefreshInitialPayment;
public sealed class RefreshInitialPaymentCommandHandler(IInitialPaymentStore store, ICurrentAccount actor, ISubscriptionBillingClient billing, ISubscriptionInvoiceSynchronization? synchronization = null) : InitialPaymentContext(store, actor, billing, synchronization), IRequestHandler<RefreshInitialPaymentCommand, JsonElement>
{
    public Task<JsonElement> Handle(RefreshInitialPaymentCommand r, CancellationToken ct)
    {
        if (r.IntentId == Guid.Empty)
            throw new ApplicationValidationException("PaymentIntentId is required.");
        return SendAsync(r.RegistrationId, null, ct, intentId: r.IntentId);
    }
}
