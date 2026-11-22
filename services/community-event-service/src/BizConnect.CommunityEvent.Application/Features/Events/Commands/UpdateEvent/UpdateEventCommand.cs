using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.UpdateEvent;
public sealed record UpdateEventCommand(Guid Tenant, Guid Id, EventUpdateRequest Request) : ICommand<EventDto>;
