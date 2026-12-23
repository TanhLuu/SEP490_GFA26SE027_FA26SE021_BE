using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Features.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.AssociationObligations.Queries.GetAssociationObligations;
/// <summary>Asked by Platform with its machine credential; the endpoint checks that the token is for this association.</summary>
public sealed record GetAssociationObligationsQuery(Guid TenantId) : IQuery<AssociationObligations>;

public sealed class GetAssociationObligationsQueryHandler(IAssociationObligationStore store, IEventFeeRefunds refunds, TimeProvider clock)
    : IRequestHandler<GetAssociationObligationsQuery, AssociationObligations>
{
    public async Task<AssociationObligations> Handle(GetAssociationObligationsQuery query, CancellationToken ct)
    {
        var tenant = query.TenantId;
        var now = clock.GetUtcNow();
        var (upcoming, running) = await store.EventCountsAsync(tenant, now, ct);
        var unfinished = await store.UnfinishedPaidEventsAsync(tenant, ct);
        var missing = await AssociationObligationRules.MissingRefundsAsync(refunds, tenant, await store.CancelledFeesAsync(tenant, ct), ct);
        var awaiting = unfinished.Count(e => e.AwaitingOutcome);
        return new(await store.OpenVotesAsync(tenant, now, ct), upcoming, running, awaiting, unfinished.Count - awaiting, missing.Count);
    }
}
