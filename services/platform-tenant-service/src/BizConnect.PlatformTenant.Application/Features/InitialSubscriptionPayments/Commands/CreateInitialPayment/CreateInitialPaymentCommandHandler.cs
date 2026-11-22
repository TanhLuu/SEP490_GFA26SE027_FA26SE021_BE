using MediatR;
using System.Text.Json;

using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.CreateInitialPayment;
public sealed class CreateInitialPaymentCommandHandler(IInitialPaymentStore store, ICurrentAccount actor, ISubscriptionBillingClient billing, ISubscriptionInvoiceSynchronization? synchronization = null) : InitialPaymentContext(store, actor, billing, synchronization), IRequestHandler<CreateInitialPaymentCommand, JsonElement>
{
    public Task<JsonElement> Handle(CreateInitialPaymentCommand r, CancellationToken ct)
    {
        if (r.ClientRequestId == Guid.Empty)
            throw new ApplicationValidationException("ClientRequestId is required.");
        return SendAsync(r.RegistrationId, r.ClientRequestId, ct, r.ReturnOrigin, returnPath: r.ReturnPath);
    }
}
