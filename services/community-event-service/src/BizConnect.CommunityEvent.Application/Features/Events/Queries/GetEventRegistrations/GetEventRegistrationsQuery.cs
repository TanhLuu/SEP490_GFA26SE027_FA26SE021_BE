using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEventRegistrations;
public sealed record GetEventRegistrationsQuery(Guid Tenant, Guid Id, PageRequest Page, string? Status) : IQuery<PageResult<EventRegistrationDto>>;
