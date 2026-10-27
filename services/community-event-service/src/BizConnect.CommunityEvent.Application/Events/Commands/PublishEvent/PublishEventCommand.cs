using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Integration;
using BizConnect.CommunityEvent.Domain.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Commands.PublishEvent;

public sealed record PublishEventCommand(Guid Tenant, Guid Id, EventVersionRequest Request) : IRequest<EventDto>;

public sealed class PublishEventCommandHandler(
    IEventRepository repository,
    EventAccess access,
    IEventFeeConfigurationBoundary billing,
    IOutboxRepository outbox,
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
        if (draft.Status != EventStatus.DRAFT) throw new EventStateException();
        if (draft.PaymentRequired && !await billing.HasValidConfigurationAsync(tenant, id, ct)) throw new EventStateException("Billing fee configuration required.");
        var e = await repository.WithLockedAsync(tenant, id, e =>
        {
            e.CheckVersion(request.Version);
            var now = clock.GetUtcNow();
            e.Transition("publish", now);
            repository.MarkEventChanged(e);
            // Committed with the transition; member Business Owners are notified after commit.
            outbox.Append(EventAnnouncements.PublishedMessage(e, now));
            return Task.FromResult(e);
        }, ct);
        return EventDto.From(e);
    }
}
