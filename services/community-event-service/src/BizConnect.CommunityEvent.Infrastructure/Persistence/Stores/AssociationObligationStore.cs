using BizConnect.CommunityEvent.Application.Features.AssociationObligations;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
public sealed class AssociationObligationStore(CommunityEventDbContext db) : IAssociationObligationStore
{
    public Task<int> OpenVotesAsync(Guid tenant, DateTimeOffset now, CancellationToken ct) =>
        db.VotingSessions.AsNoTracking().CountAsync(s => s.TenantId == tenant && s.Status == VotingSessionStatus.OPEN && s.OpensAt <= now, ct);

    public async Task<(int Upcoming, int Running)> EventCountsAsync(Guid tenant, DateTimeOffset now, CancellationToken ct)
    {
        var live = db.Events.AsNoTracking().Where(e => e.TenantId == tenant && (e.Status == EventStatus.PUBLISHED || e.Status == EventStatus.OPEN || e.Status == EventStatus.CLOSED));
        return (await live.CountAsync(e => e.StartsAt > now, ct), await live.CountAsync(e => e.StartsAt <= now && e.EndsAt > now, ct));
    }

    public Task<IReadOnlyList<PaidEventRow>> UnfinishedPaidEventsAsync(Guid tenant, CancellationToken ct) => RowsAsync(db.Events.Where(e => e.TenantId == tenant && e.PaymentRequired
        && (e.Status == EventStatus.PUBLISHED || e.Status == EventStatus.OPEN || e.Status == EventStatus.CLOSED || e.Status == EventStatus.CANCELLING)
        && db.EventRegistrations.Any(r => r.EventId == e.EventId && r.Status == EventRegistrationStatus.CONFIRMED)), ct);

    public Task<IReadOnlyList<PaidEventRow>> CancelledPaidEventsAsync(Guid tenant, IReadOnlyList<Guid> events, CancellationToken ct) =>
        RowsAsync(db.Events.Where(e => e.TenantId == tenant && e.Status == EventStatus.CANCELLED && events.Contains(e.EventId)), ct);

    public async Task<IReadOnlyList<CancelledFeeRow>> CancelledFeesAsync(Guid tenant, CancellationToken ct) => await (
        from r in db.EventRegistrations.AsNoTracking()
        join e in db.Events.AsNoTracking() on r.EventId equals e.EventId
        where e.TenantId == tenant && e.PaymentRequired && e.Status == EventStatus.CANCELLED && r.BillingInvoiceId != null
        orderby r.RegisteredAt, r.RegistrationId
        select new CancelledFeeRow(e.EventId, r.RegistrationId, r.CompanyId)).ToArrayAsync(ct);

    private async Task<IReadOnlyList<PaidEventRow>> RowsAsync(IQueryable<Event> events, CancellationToken ct) => await events.AsNoTracking()
        .Select(e => new PaidEventRow(e.EventId, e.Title, e.Status, e.StartsAt, e.EndsAt, e.Version,
            e.Status == EventStatus.CLOSED && db.AdminActivities.Any(a => a.TenantId == e.TenantId && a.ResourceId == e.EventId && a.Action == EventOutcomes.Pending),
            db.Attendances.Any(a => a.EventId == e.EventId),
            db.EventRegistrations.Count(r => r.EventId == e.EventId && r.Status == EventRegistrationStatus.CONFIRMED))).ToArrayAsync(ct);
}
