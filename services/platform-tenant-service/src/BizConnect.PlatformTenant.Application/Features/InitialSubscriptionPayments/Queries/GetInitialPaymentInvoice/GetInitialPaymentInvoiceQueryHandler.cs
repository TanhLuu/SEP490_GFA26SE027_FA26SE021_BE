using MediatR;
using System.Text.Json;

using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Queries.GetInitialPaymentInvoice;
public sealed class GetInitialPaymentInvoiceQueryHandler(IInitialPaymentStore store, ICurrentAccount actor, ISubscriptionBillingClient billing, ISubscriptionInvoiceSynchronization? synchronization = null) : InitialPaymentContext(store, actor, billing, synchronization), IRequestHandler<GetInitialPaymentInvoiceQuery, JsonElement>
{
    public Task<JsonElement> Handle(GetInitialPaymentInvoiceQuery r, CancellationToken ct)
    {
        return SendAsync(r.RegistrationId, null, ct);
    }
}
