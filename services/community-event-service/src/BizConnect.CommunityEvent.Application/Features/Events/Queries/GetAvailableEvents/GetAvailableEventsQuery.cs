using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.GetAvailableEvents;
public sealed record GetAvailableEventsQuery(Guid Tenant, PageRequest Page, string? View = null) : IQuery<PageResult<EventSummary>>;
