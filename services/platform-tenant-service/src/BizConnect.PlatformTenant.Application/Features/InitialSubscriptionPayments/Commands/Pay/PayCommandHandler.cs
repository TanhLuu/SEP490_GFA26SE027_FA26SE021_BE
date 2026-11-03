using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;
using BizConnect.PlatformTenant.Application.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.Pay;
public sealed class PayCommandHandler(IInitialPaymentStore store, ICurrentAccount actor, ISubscriptionBillingClient billing, ISubscriptionInvoiceSynchronization? synchronization = null) : InitialPaymentContext(store, actor, billing, synchronization), IRequestHandler<PayCommand, JsonElement>
{
    public Task<JsonElement> Handle(PayCommand r, CancellationToken ct)
    {
        if (r.ClientRequestId == Guid.Empty)
            throw new ApplicationValidationException("ClientRequestId is required.");
        return SendAsync(r.RegistrationId, r.ClientRequestId, ct, r.ReturnOrigin, returnPath: r.ReturnPath);
    }
}
