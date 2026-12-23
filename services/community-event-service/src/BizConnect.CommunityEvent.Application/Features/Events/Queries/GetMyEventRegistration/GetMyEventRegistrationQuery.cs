using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.GetMyEventRegistration;
public sealed record GetMyEventRegistrationQuery(Guid Tenant, Guid Id) : IQuery<EventRegistrationDto>, IOwnRegistrationRead;
