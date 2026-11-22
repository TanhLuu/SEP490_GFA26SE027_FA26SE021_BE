using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.CompleteEvent;
public sealed record CompleteEventCommand(Guid Tenant, Guid Id, EventVersionRequest Request) : ICommand<EventDto>;
