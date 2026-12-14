using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using System.Linq.Expressions;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Application.Features.Meetings;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

public sealed class MeetingStore(B2BNetworkingDbContext db, IClock clock, ICompanyRepresentativeDirectory? representatives = null) : IMeetingStore
{
    public Task<Meeting?> ByRequestAsync(Guid account, Guid key, CancellationToken ct) =>
        db.Meetings.AsNoTracking().SingleOrDefaultAsync(x => x.CreatedByAccountId == account && x.ClientRequestId == key, ct);
    public Task<List<Meeting>> UpcomingAsync(Guid connection, DateTimeOffset now, CancellationToken ct) =>
        db.Meetings.Where(x => x.ConnectionId == connection && x.StartsAt > now &&
            (x.Status == MeetingStatus.PROPOSED || x.Status == MeetingStatus.CONFIRMED)).ToListAsync(ct);
    public async Task<IReadOnlyList<Guid>> TenantContextsAsync(Guid connection, CancellationToken ct) =>
        await db.ConnectionContexts.AsNoTracking().Where(x => x.ConnectionId == connection && x.TenantId != null)
            .Select(x => x.TenantId!.Value).Distinct().OrderBy(x => x).ToArrayAsync(ct);
    // Fresh parent snapshot on both sides of external verification; never cached tracking state.
    public Task<Connection?> ConnectionAsync(Guid company, Guid id, CancellationToken ct) =>
        db.Connections.AsNoTracking().SingleOrDefaultAsync(x => x.ConnectionId == id && (x.CompanyAId == company || x.CompanyBId == company), ct);
    private IQueryable<Meeting> Own(Guid company) => db.Meetings.Where(x =>
        db.Connections.Any(c => c.ConnectionId == x.ConnectionId && (c.CompanyAId == company || c.CompanyBId == company)));
    public Task<Meeting?> GetAsync(Guid company, Guid id, CancellationToken ct) => Own(company).SingleOrDefaultAsync(x => x.MeetingId == id, ct);
    public Task<List<MeetingParticipant>> ParticipantsAsync(Guid id, CancellationToken ct) =>
        db.MeetingParticipants.Where(x => x.MeetingId == id).OrderBy(x => x.MeetingParticipantId).ToListAsync(ct);
    public void Add(Meeting meeting) => db.Meetings.Add(meeting);
    public void Add(MeetingParticipant participant) => db.MeetingParticipants.Add(participant);
    public void Add(MeetingHistory history) => db.MeetingHistories.Add(history);
    private static readonly Expression<Func<Meeting, MeetingView>> Projection =
        x => new(x.MeetingId, x.ConnectionId, x.Title, x.Description, x.MeetingType.ToString(), x.LocationText, x.MeetingUrl,
            x.StartsAt, x.EndsAt, x.Status.ToString(), x.CreatedByAccountId, x.CreatedAt, x.Version);
    public async Task<MeetingDetailView?> DetailAsync(Guid company, Guid id, CancellationToken ct)
    {
        var meeting = await Own(company).AsNoTracking().Where(x => x.MeetingId == id).Select(Projection).SingleOrDefaultAsync(ct);
        if (meeting is null) return null;
        var participants = await db.MeetingParticipants.AsNoTracking().Where(x => x.MeetingId == id)
            .OrderBy(x => x.MeetingParticipantId).Select(x => new MeetingParticipantView(x.MeetingParticipantId, x.MeetingId,
                x.CompanyId, x.AccountId, x.ResponseStatus.ToString(), x.RespondedAt,
                null,
                db.Companies.Where(c => c.CompanyId == x.CompanyId).Select(c => c.DisplayName).FirstOrDefault())).ToListAsync(ct);
        var names = await External.RepresentativeDisplayNames.ReadAsync(representatives, participants.Select(p => p.CompanyId), ct);
        participants = participants.Select(p => p with { AccountName = names.GetValueOrDefault((p.AccountId, p.CompanyId)) }).ToList();
        return new(meeting, participants);
    }
    public async Task<PagedResult<MeetingView>> ListAsync(Guid company, string? status, DateTimeOffset? from, DateTimeOffset? to, int page, int size, CancellationToken ct, string? view = null, Guid? account = null)
    {
        var query = Own(company).AsNoTracking();
        if (status is not null)
        {
            var exact = DomainEnum.TryParse<MeetingStatus>(status, out var parsed) ? parsed : throw new ArgumentException("Unvalidated filter.", nameof(status));
            query = query.Where(x => x.Status == exact);
        }
        var now = clock.UtcNow;
        if (view == "overlap")
            query = query.Where(x => x.Status == MeetingStatus.CONFIRMED && x.StartsAt < to && x.EndsAt > from);
        else
        {
            if (from is not null) query = query.Where(x => x.StartsAt >= from);
            if (to is not null) query = query.Where(x => x.StartsAt <= to);
        }
        var pending = db.MeetingParticipants.Where(p => p.CompanyId == company && p.AccountId == account &&
            p.ResponseStatus == MeetingResponseStatus.PENDING).Select(p => p.MeetingId);
        query = view switch
        {
            "pending" => query.Where(x => x.Status == MeetingStatus.PROPOSED && x.StartsAt > now && pending.Contains(x.MeetingId)),
            "upcoming" => query.Where(x => x.Status == MeetingStatus.CONFIRMED && x.EndsAt > now ||
                x.Status == MeetingStatus.PROPOSED && x.StartsAt > now && !pending.Contains(x.MeetingId)),
            "history" => query.Where(x => x.Status == MeetingStatus.PROPOSED ? x.StartsAt <= now :
                x.Status != MeetingStatus.CONFIRMED || x.EndsAt <= now),
            _ => query
        };
        var ordered = view == "history" ? query.OrderByDescending(x => x.StartsAt) : query.OrderBy(x => x.StartsAt);
        var result = await PageAsync(ordered.ThenBy(x => x.MeetingId).Select(Projection), page, size, ct);
        var ids = result.Items.Select(x => x.MeetingId).ToArray();
        var partners = await (from p in db.MeetingParticipants
                              join c in db.Companies on p.CompanyId equals c.CompanyId
                              where ids.Contains(p.MeetingId) && p.CompanyId != company
                              select new { p.MeetingId, c.DisplayName }).Distinct().ToDictionaryAsync(x => x.MeetingId, x => x.DisplayName, ct);
        var waiting = await pending.Where(id => ids.Contains(id)).ToListAsync(ct);
        return result with { Items = result.Items.Select(x => x with
        {
            PartnerName = partners.GetValueOrDefault(x.MeetingId),
            NeedsResponse = x.Status == "PROPOSED" && waiting.Contains(x.MeetingId)
        }).ToArray() };
    }
    public async Task<PagedResult<MeetingHistoryView>?> HistoryAsync(Guid company, Guid id, int page, int size, CancellationToken ct)
    {
        if (!await Own(company).AsNoTracking().AnyAsync(x => x.MeetingId == id, ct)) return null;
        return await PageAsync(db.MeetingHistories.AsNoTracking().Where(x => x.MeetingId == id)
            .OrderBy(x => x.OccurredAt).ThenBy(x => x.MeetingHistoryId)
            .Select(x => new MeetingHistoryView(x.MeetingHistoryId, x.MeetingId, x.EventType, x.Details, x.ChangedByAccountId, x.OccurredAt)), page, size, ct);
    }
    private static async Task<PagedResult<T>> PageAsync<T>(IQueryable<T> query, int page, int size, CancellationToken ct)
    {
        var count = await query.CountAsync(ct);
        return new(await query.Skip(new Pagination(page, size).Offset).Take(size).ToListAsync(ct), page, size, count);
    }
}

