using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Queries.GetEvents;

public sealed record GetEventsQuery(Guid Tenant, PageRequest Page, string? Status = null) : IRequest<PageResult<EventSummary>>;

public sealed class GetEventsQueryHandler(
    IEventRepository repository,
    EventAccess access) : IRequestHandler<GetEventsQuery, PageResult<EventSummary>>
{
    public Task<PageResult<EventSummary>> Handle(GetEventsQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var page = message.Page;
        access.Manage(tenant, true);
        if ((message.Status is not null && !EnumText.IsDefined<EventStatus>(message.Status))) throw new ArgumentException("Invalid event status.");
        return repository.ListAsync(tenant, page, null, ct, status: message.Status);
    }
}
