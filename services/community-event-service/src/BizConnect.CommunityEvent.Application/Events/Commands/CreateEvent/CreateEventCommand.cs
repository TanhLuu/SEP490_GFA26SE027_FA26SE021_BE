using BizConnect.CommunityEvent.Domain.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Commands.CreateEvent;

public sealed record CreateEventCommand(Guid Tenant, EventConfiguration Request) : IRequest<EventDto>;

public sealed class CreateEventCommandHandler(EventDraftCreator creator) : IRequestHandler<CreateEventCommand, EventDto>
{
    public Task<EventDto> Handle(CreateEventCommand message, CancellationToken ct) =>
        creator.CreateAsync(message.Tenant, message.Request, ct);
}
