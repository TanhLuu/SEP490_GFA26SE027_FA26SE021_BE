using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEvent;
public sealed record GetEventQuery(Guid Tenant, Guid Id) : IQuery<EventDto>, IOwnRegistrationRead;
