using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Commands.PublishEvent;

public sealed record PublishEventCommand(Guid Tenant, Guid Id, EventVersionRequest Request) : IRequest<EventDto>;

public sealed class PublishEventCommandHandler(
    IEventRepository repository,
    EventAccess access,
    IEventFeeConfigurationBoundary billing,
    TimeProvider clock) : IRequestHandler<PublishEventCommand, EventDto>
{
    public async Task<EventDto> Handle(PublishEventCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        access.Manage(tenant);

        var draft = await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException();
        draft.CheckVersion(request.Version);
        if (draft.Status != "DRAFT" || draft.Visibility == "TARGETED") throw new EventStateException();
        if (draft.PaymentRequired && !await billing.HasValidConfigurationAsync(tenant, id, ct)) throw new EventStateException("Billing fee configuration required.");
        var e = await repository.WithLockedAsync(tenant, id, e =>
        {
            e.CheckVersion(request.Version);
            e.Transition("publish", clock.GetUtcNow());
            repository.MarkEventChanged(e);
            return Task.FromResult(e);
        }, ct);
        return EventDto.From(e);
    }
}
