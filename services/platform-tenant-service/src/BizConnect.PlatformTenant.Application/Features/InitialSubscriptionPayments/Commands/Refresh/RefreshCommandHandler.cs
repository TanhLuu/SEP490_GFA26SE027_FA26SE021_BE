using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;
using BizConnect.PlatformTenant.Application.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.Refresh;
public sealed class RefreshCommandHandler(IInitialPaymentStore store, ICurrentAccount actor, ISubscriptionBillingClient billing, ISubscriptionInvoiceSynchronization? synchronization = null) : InitialPaymentContext(store, actor, billing, synchronization), IRequestHandler<RefreshCommand, JsonElement>
{
    public Task<JsonElement> Handle(RefreshCommand r, CancellationToken ct)
    {
        if (r.IntentId == Guid.Empty)
            throw new ApplicationValidationException("PaymentIntentId is required.");
        return SendAsync(r.RegistrationId, null, ct, intentId: r.IntentId);
    }
}
