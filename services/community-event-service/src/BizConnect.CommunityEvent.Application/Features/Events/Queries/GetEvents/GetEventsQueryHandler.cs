using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEvents;
public sealed class GetEventsQueryHandler(IEventStore repository, ICommunityAccessAuthorizer authorizer) : IRequestHandler<GetEventsQuery, PageResult<EventSummary>>
{
    public Task<PageResult<EventSummary>> Handle(GetEventsQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var page = message.Page;
        EventAccessRules.Manage(authorizer, tenant, true);
        if ((message.Status is not null && !EnumText.IsDefined<EventStatus>(message.Status)))
            throw new ArgumentException("Invalid event status.");
        return repository.ListAsync(tenant, page, null, ct, status: message.Status);
    }
}
