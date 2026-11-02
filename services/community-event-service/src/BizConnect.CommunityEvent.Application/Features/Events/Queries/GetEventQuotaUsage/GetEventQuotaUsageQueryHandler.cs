using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEventQuotaUsage;
public sealed class GetEventQuotaUsageQueryHandler(IEventStore events, IEventQuotaPolicy quota, ICommunityAccessAuthorizer authorizer, TimeProvider clock) : MediatR.IRequestHandler<GetEventQuotaUsageQuery, EventQuotaUsage>
{
    public async Task<EventQuotaUsage> Handle(GetEventQuotaUsageQuery query, CancellationToken ct)
    {
        EventAccessRules.Manage(authorizer, query.TenantId, true);
        var limit = await quota.LimitAsync(query.TenantId, ct);
        var(from, until) = BizConnect.Time.VietnamTime.Month(clock.GetUtcNow());
        return new(query.TenantId, "EVENTS_PER_MONTH", await events.CountCreatedAsync(query.TenantId, from, until, ct), limit, from, until);
    }
}
