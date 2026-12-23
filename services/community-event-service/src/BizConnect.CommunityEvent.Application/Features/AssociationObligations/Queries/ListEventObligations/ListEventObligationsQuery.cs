using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.AssociationObligations.Queries.ListEventObligations;
/// <summary>The paid events a suspended association must still settle, for the Super Admin who settles them in its place.</summary>
public sealed record ListEventObligationsQuery(Guid TenantId) : IQuery<IReadOnlyList<EventObligation>>;

public sealed class ListEventObligationsQueryHandler(IAssociationObligationStore store, IEventFeeRefunds refunds, IParticipantDirectory names, ICurrentActor actor,
    ICommunityPackagePolicy tenants, TimeProvider clock) : IRequestHandler<ListEventObligationsQuery, IReadOnlyList<EventObligation>>
{
    /// <summary>The company directory answers at most this many names per lookup.</summary>
    private const int NameBatch = 100;

    public async Task<IReadOnlyList<EventObligation>> Handle(ListEventObligationsQuery query, CancellationToken ct)
    {
        var tenant = query.TenantId;
        await AssociationObligationRules.RequirePlatformAsync(actor, tenants, tenant, ct);
        var fees = await store.CancelledFeesAsync(tenant, ct);
        var missing = await AssociationObligationRules.MissingRefundsAsync(refunds, tenant, fees, ct);
        var owed = fees.Where(f => missing.ContainsKey(f.RegistrationId)).ToLookup(f => f.EventId);
        var companies = new Dictionary<Guid, string?>();
        foreach (var batch in owed.SelectMany(g => g).Select(f => f.CompanyId).Distinct().Chunk(NameBatch))
            foreach (var name in await names.ReadAsync(tenant, [], batch, ct))
                companies[name.CompanyId] = name.CompanyName;
        var now = clock.GetUtcNow();
        var rows = (await store.UnfinishedPaidEventsAsync(tenant, ct)).Concat(await store.CancelledPaidEventsAsync(tenant, owed.Select(g => g.Key).ToArray(), ct));
        return rows.OrderBy(e => e.StartsAt).ThenBy(e => e.EventId).Select(e => new EventObligation(e.EventId, e.Title, e.Status, e.StartsAt, e.EndsAt, e.Version,
            e.AwaitingOutcome, e.HasAttendance && now >= e.StartsAt, e.PaidRegistrations,
            owed[e.EventId].Select(f => new RefundObligation(f.RegistrationId, f.CompanyId, companies.GetValueOrDefault(f.CompanyId), missing[f.RegistrationId].InvoiceNumber, missing[f.RegistrationId].PaidAmount)).ToArray())).ToArray();
    }
}
