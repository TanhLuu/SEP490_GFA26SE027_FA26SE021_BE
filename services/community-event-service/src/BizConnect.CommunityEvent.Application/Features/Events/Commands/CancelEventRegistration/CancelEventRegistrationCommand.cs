using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.CancelEventRegistration;
public sealed record CancelEventRegistrationCommand(Guid Tenant, Guid Id, EventVersionRequest Request) : ICommand<EventRegistrationDto>;
