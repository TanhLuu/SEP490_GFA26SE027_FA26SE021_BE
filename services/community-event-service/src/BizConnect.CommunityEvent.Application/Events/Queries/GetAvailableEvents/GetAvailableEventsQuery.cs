using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Queries.GetAvailableEvents;

public sealed record GetAvailableEventsQuery(Guid Tenant, PageRequest Page, string? View = null) : IRequest<PageResult<EventSummary>>;

public sealed class GetAvailableEventsQueryHandler(
    IEventRepository repository,
    EventAccess access) : IRequestHandler<GetAvailableEventsQuery, PageResult<EventSummary>>
{
    public async Task<PageResult<EventSummary>> Handle(GetAvailableEventsQuery message, CancellationToken ct)
    {
        if (message.View is not (null or "upcoming" or "registered" or "past")) throw new ArgumentException("Invalid event view.");
        var tenant = message.Tenant;
        var page = message.Page;
        return await repository.ListAsync(tenant, page, await access.ResolveAsync(tenant, ct), ct, message.View);
    }
}
