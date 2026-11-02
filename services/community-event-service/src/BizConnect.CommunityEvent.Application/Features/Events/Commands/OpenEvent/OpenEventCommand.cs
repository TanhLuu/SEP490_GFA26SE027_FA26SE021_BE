using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.OpenEvent;
public sealed record OpenEventCommand(Guid Tenant, Guid Id, EventVersionRequest Request) : ICommand<EventDto>;
