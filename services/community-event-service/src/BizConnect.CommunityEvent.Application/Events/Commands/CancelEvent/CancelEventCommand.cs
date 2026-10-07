using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Commands.CancelEvent;

public sealed record CancelEventCommand(Guid Tenant, Guid Id, EventVersionRequest Request) : IRequest<EventDto>;

public sealed class CancelEventCommandHandler(
    IEventRepository repository,
    EventAccess access,
    TimeProvider clock) : IRequestHandler<CancelEventCommand, EventDto>
{
    public async Task<EventDto> Handle(CancelEventCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        access.Manage(tenant);

        var e = await repository.WithLockedAsync(tenant, id, e =>
        {
            e.CheckVersion(request.Version);
            e.Transition("cancel", clock.GetUtcNow());
            repository.MarkEventChanged(e);
            return Task.FromResult(e);
        }, ct);
        return EventDto.From(e);
    }
}
