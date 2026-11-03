using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;
using BizConnect.PlatformTenant.Application.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Queries.Invoice;
public sealed class InvoiceQueryHandler(IInitialPaymentStore store, ICurrentAccount actor, ISubscriptionBillingClient billing, ISubscriptionInvoiceSynchronization? synchronization = null) : InitialPaymentContext(store, actor, billing, synchronization), IRequestHandler<InvoiceQuery, JsonElement>
{
    public Task<JsonElement> Handle(InvoiceQuery r, CancellationToken ct)
    {
        return SendAsync(r.RegistrationId, null, ct);
    }
}
