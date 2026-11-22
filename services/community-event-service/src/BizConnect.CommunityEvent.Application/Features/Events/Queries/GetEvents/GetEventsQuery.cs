using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEvents;
public sealed record GetEventsQuery(Guid Tenant, PageRequest Page, string? Status = null, bool Upcoming = false) : IQuery<PageResult<EventSummary>>;
