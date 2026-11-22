using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents.Commands.PublishIamEvents;
public sealed class PublishIamEventsCommandHandler(IOutboxDispatcher transport) : IRequestHandler<PublishIamEventsCommand, OutboxDispatchResult>
{
    public Task<OutboxDispatchResult> Handle(PublishIamEventsCommand r, CancellationToken ct) => transport.DispatchDueAsync(ct);
}
