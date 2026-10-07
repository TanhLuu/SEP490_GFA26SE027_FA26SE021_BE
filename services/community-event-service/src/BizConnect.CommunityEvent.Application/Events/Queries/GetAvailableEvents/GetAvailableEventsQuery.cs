using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Queries.GetAvailableEvents;

public sealed record GetAvailableEventsQuery(Guid Tenant, PageRequest Page) : IRequest<PageResult<EventSummary>>;

public sealed class GetAvailableEventsQueryHandler(
    IEventRepository repository,
    EventAccess access) : IRequestHandler<GetAvailableEventsQuery, PageResult<EventSummary>>
{
    public async Task<PageResult<EventSummary>> Handle(GetAvailableEventsQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var page = message.Page;
        return await repository.ListAsync(tenant, page, await access.ResolveAsync(tenant, ct), ct);
    }
}
