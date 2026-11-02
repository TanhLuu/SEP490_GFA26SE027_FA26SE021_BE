using MediatR;
using BizConnect.PlatformTenant.Application.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.OutboxDelivery.Commands.PublishInvoiceOutbox;
public sealed class PublishInvoiceOutboxCommandHandler(IInvoiceOutboxTransport transport) : IRequestHandler<PublishInvoiceOutboxCommand, int>
{
    public Task<int> Handle(PublishInvoiceOutboxCommand r, CancellationToken ct) => transport.DispatchDueAsync(ct);
}
