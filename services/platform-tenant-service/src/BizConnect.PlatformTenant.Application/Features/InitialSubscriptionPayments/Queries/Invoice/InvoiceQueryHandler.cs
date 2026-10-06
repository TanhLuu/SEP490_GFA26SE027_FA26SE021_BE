using BizConnect.PlatformTenant.Application.Abstractions;
using MediatR;
using System.Text.Json;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Queries.Invoice;

public sealed class InvoiceQueryHandler(IInitialSubscriptionPayment service)
    : IRequestHandler<InvoiceQuery, JsonElement>
{
    public Task<JsonElement> Handle(InvoiceQuery request, CancellationToken cancellationToken) =>
        service.GetInvoiceAsync(request.RegistrationId, cancellationToken);
}
