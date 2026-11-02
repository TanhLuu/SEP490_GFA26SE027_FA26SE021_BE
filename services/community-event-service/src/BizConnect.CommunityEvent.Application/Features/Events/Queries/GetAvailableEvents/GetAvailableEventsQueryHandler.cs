using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.ResolveEventParticipant;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.GetAvailableEvents;
public sealed class GetAvailableEventsQueryHandler(ISender sender, IEventStore repository) : IRequestHandler<GetAvailableEventsQuery, PageResult<EventSummary>>
{
    public async Task<PageResult<EventSummary>> Handle(GetAvailableEventsQuery message, CancellationToken ct)
    {
        if (message.View is not (null or "upcoming" or "registered" or "past"))
            throw new ArgumentException("Invalid event view.");
        var tenant = message.Tenant;
        var page = message.Page;
        return await repository.ListAsync(tenant, page, await sender.Send(new ResolveEventParticipantQuery(tenant), ct), ct, message.View);
    }
}
