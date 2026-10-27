using BizConnect.CommunityEvent.Domain;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Commands.CancelEvent;

public sealed record CancelEventCommand(Guid Tenant, Guid Id, EventVersionRequest Request) : IRequest<EventDto>;

public sealed class CancelEventCommandHandler(
    IEventRepository repository,
    EventAccess access,
    IEventPaymentCancellation payments,
    TimeProvider clock) : IRequestHandler<CancelEventCommand, EventDto>
{
    public async Task<EventDto> Handle(CancelEventCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        access.Manage(tenant);

        var e = await repository.WithLockedAsync(tenant, id, async e =>
        {
            e.CheckVersion(request.Version);
            if (e.Status is not (EventStatus.DRAFT or EventStatus.PUBLISHED or EventStatus.OPEN or EventStatus.CLOSED)) throw new BizConnect.CommunityEvent.Domain.Events.EventStateException();
            var registrations = await repository.LifecycleRegistrationsAsync(id, ct);
            if (e.PaymentRequired) await payments.CancelUnpaidAsync(tenant, id, registrations.Select(r => r.RegistrationId).ToArray(), ct);
            e.Transition("cancel", clock.GetUtcNow());
            foreach (var r in registrations.Where(r => r.Status != EventRegistrationStatus.CANCELLED)) r.Cancel(e, clock.GetUtcNow());
            repository.MarkEventChanged(e);
            return e;
        }, ct);
        return EventDto.From(e);
    }
}
