using MediatR;
using BizConnect.PlatformTenant.Application.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.OutboxDelivery.Commands.PublishIamOutbox;
public sealed class PublishIamOutboxCommandHandler(IOutboxDispatcher transport) : IRequestHandler<PublishIamOutboxCommand, OutboxDispatchResult>
{
    public Task<OutboxDispatchResult> Handle(PublishIamOutboxCommand r, CancellationToken ct) => transport.DispatchDueAsync(ct);
}
