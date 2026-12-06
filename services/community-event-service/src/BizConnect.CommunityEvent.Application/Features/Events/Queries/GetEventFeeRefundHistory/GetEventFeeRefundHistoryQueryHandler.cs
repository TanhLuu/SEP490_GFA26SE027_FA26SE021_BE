using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEventFeeRefundHistory;
public sealed class GetEventFeeRefundHistoryQueryHandler(IEventStore events, IEventRegistrationStore registrations, IEventFeeRefunds refunds, ICommunityAccessAuthorizer authorizer) : IRequestHandler<GetEventFeeRefundHistoryQuery, IReadOnlyList<EventFeeRefundHistoryEntry>>
{
    public async Task<IReadOnlyList<EventFeeRefundHistoryEntry>> Handle(GetEventFeeRefundHistoryQuery query, CancellationToken ct)
    {
        // Staff who read the registrations also read the refund history; only the Association Admin changes it.
        EventAccessRules.Manage(authorizer, query.Tenant, true);
        var (_, registration) = await EventFeeRefundRules.PaidRegistrationAsync(events, registrations, query.Tenant, query.EventId, query.RegistrationId, ct);
        return await refunds.HistoryAsync(query.Tenant, registration.RegistrationId, ct);
    }
}
