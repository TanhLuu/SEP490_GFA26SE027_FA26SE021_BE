using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.CancelEvent;
public sealed record CancelEventCommand(Guid Tenant, Guid Id, EventCancelRequest Request) : ICommand<EventDto>, IAllowedWhileSuspended;
