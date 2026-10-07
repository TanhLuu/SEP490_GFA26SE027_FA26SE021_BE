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

        var e = await repository.WithLockedAsync(tenant, id, e =>
        {
            e.CheckVersion(request.Version);
            e.Transition("complete", clock.GetUtcNow());
            repository.MarkEventChanged(e);
            return Task.FromResult(e);
        }, ct);
        return EventDto.From(e);
    }
}
