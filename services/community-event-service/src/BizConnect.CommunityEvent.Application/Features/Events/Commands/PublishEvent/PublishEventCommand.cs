using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.PublishEvent;
public sealed record PublishEventCommand(Guid Tenant, Guid Id, EventVersionRequest Request) : ICommand<EventDto>;
