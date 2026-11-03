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

public sealed class MeetingStore(B2BNetworkingDbContext db, ICompanyRepresentativeDirectory? representatives = null) : IMeetingStore
{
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
        if (representatives is not null)
            foreach (var participantCompany in participants.Select(p => p.CompanyId).Distinct())
            {
                try
                {
                    var names = (await representatives.GetAsync(participantCompany, ct)).ToDictionary(p => p.AccountId, p => p.DisplayName);
                    participants = participants.Select(p => p.CompanyId == participantCompany
                        ? p with { AccountName = names.GetValueOrDefault(p.AccountId) } : p).ToList();
                }
                catch (RequestFailure e) when (e.Status == 503) { /* Preserve meeting access when the name authority is unavailable. */ }
            }
        return new(meeting, participants);
    }
    public Task<PagedResult<MeetingView>> ListAsync(Guid company, string? status, DateTimeOffset? from, DateTimeOffset? to, int page, int size, CancellationToken ct)
    {
        var query = Own(company).AsNoTracking();
        if (status is not null)
        {
            var exact = DomainEnum.TryParse<MeetingStatus>(status, out var parsed) ? parsed : throw new ArgumentException("Unvalidated filter.", nameof(status));
            query = query.Where(x => x.Status == exact);
        }
        if (from is not null) query = query.Where(x => x.StartsAt >= from);
        if (to is not null) query = query.Where(x => x.StartsAt <= to);
        return PageAsync(query.OrderBy(x => x.StartsAt).ThenBy(x => x.MeetingId).Select(Projection), page, size, ct);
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

