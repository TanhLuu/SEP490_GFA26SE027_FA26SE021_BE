using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Commands.UpdateEvent;

public sealed record UpdateEventCommand(Guid Tenant, Guid Id, EventUpdateRequest Request) : IRequest<EventDto>;

public sealed class UpdateEventCommandHandler(
    IEventRepository repository,
    EventAccess access,
    TimeProvider clock) : IRequestHandler<UpdateEventCommand, EventDto>
{
    public async Task<EventDto> Handle(UpdateEventCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        access.Manage(tenant);
        var e = await repository.WithLockedAsync(tenant, id, e =>
        {
            e.CheckVersion(request.Version);
            e.Update(request.Configuration, clock.GetUtcNow());
            repository.MarkEventChanged(e);
            return Task.FromResult(e);
        }, ct);
        return EventDto.From(e);
    }
}
