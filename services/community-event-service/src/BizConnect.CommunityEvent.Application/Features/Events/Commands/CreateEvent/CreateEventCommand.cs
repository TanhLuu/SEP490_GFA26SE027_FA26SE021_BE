using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Domain.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.CreateEvent;
public sealed record CreateEventCommand(Guid Tenant, EventConfiguration Request) : ICommand<EventDto>;
