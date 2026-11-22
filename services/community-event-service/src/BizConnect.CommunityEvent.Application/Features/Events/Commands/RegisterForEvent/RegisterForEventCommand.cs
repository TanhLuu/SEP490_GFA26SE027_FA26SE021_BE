using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.RegisterForEvent;
public sealed record RegisterForEventCommand(Guid Tenant, Guid Id) : ICommand<EventRegistrationDto>;
