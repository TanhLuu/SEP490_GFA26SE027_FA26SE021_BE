using BizConnect.CommunityEvent.Domain;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Commands.CompleteEvent;

public sealed record CompleteEventCommand(Guid Tenant, Guid Id, EventVersionRequest Request) : IRequest<EventDto>;

public sealed class CompleteEventCommandHandler(
    IEventRepository repository,
    EventAccess access,
    TimeProvider clock) : IRequestHandler<CompleteEventCommand, EventDto>
{
    public async Task<EventDto> Handle(CompleteEventCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        access.Manage(tenant);

        var e = await repository.WithLockedAsync(tenant, id, async e =>
        {
            e.CheckVersion(request.Version);
            if ((await repository.LifecycleRegistrationsAsync(id, ct)).Any(r => r.Status == EventRegistrationStatus.PENDING_PAYMENT))
                throw new BizConnect.CommunityEvent.Domain.Events.EventStateException("Resolve pending event payments before completion.");
            e.Transition("complete", clock.GetUtcNow());
            repository.MarkEventChanged(e);
            return e;
        }, ct);
        return EventDto.From(e);
    }
}
