using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Commands.CloseEvent;

public sealed record CloseEventCommand(Guid Tenant, Guid Id, EventVersionRequest Request) : IRequest<EventDto>;

public sealed class CloseEventCommandHandler(
    IEventRepository repository,
    EventAccess access,
    TimeProvider clock) : IRequestHandler<CloseEventCommand, EventDto>
{
    public async Task<EventDto> Handle(CloseEventCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        access.Manage(tenant);

        var e = await repository.WithLockedAsync(tenant, id, e =>
        {
            e.CheckVersion(request.Version);
            e.Transition("close", clock.GetUtcNow());
            repository.MarkEventChanged(e);
            return Task.FromResult(e);
        }, ct);
        return EventDto.From(e);
    }
}
