using System.Linq.Expressions;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Networking;
using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class NetworkingRepository(B2BNetworkingDbContext db) : INetworkingRepository
{
    public Task<BusinessIntroduction?> GetIntroductionAsync(Guid id, CancellationToken ct) =>
        db.BusinessIntroductions.SingleOrDefaultAsync(x => x.IntroductionId == id, ct);
    public void Add(BusinessIntroduction introduction) => db.BusinessIntroductions.Add(introduction);
    public Task<Connection?> FindPairAsync(CompanyPair pair, CancellationToken ct) =>
        db.Connections.SingleOrDefaultAsync(x => x.CompanyAId == pair.CompanyAId && x.CompanyBId == pair.CompanyBId, ct);
    public Task<Connection?> GetConnectionAsync(Guid company, Guid id, CancellationToken ct) =>
        db.Connections.SingleOrDefaultAsync(x => x.ConnectionId == id && (x.CompanyAId == company || x.CompanyBId == company), ct);
    public void Add(Connection connection) => db.Connections.Add(connection);
    public Task<bool> HasContextAsync(Guid connection, Guid tenant, string source, Guid? reference, CancellationToken ct) =>
        db.ConnectionContexts.AnyAsync(x => x.ConnectionId == connection && x.TenantId == tenant &&
            x.SourceType == source && x.SourceRefId == reference, ct);
    public void Add(ConnectionContext context) => db.ConnectionContexts.Add(context);
    public void Add(ConnectionHistory history) => db.ConnectionHistories.Add(history);
    private IQueryable<BusinessIntroduction> OwnIntroductions(Guid company) =>
        db.BusinessIntroductions.AsNoTracking().Where(x => x.FromCompanyId == company || x.ToCompanyId == company ||
            x.IntroducerType == "BUSINESS" && x.IntroducerId == company);
    private IQueryable<Connection> OwnConnections(Guid company) =>
        db.Connections.AsNoTracking().Where(x => x.CompanyAId == company || x.CompanyBId == company);
    private Expression<Func<BusinessIntroduction, IntroductionView>> IntroductionProjection =>
        x => new(x.IntroductionId, x.IntroducerType, x.IntroducerId, x.FromCompanyId, x.ToCompanyId,
            x.BusinessNeedId, x.Message, x.Status, x.CreatedAt,
            db.Companies.Where(c => c.CompanyId == x.FromCompanyId).Select(c => c.DisplayName).FirstOrDefault(),
            db.Companies.Where(c => c.CompanyId == x.ToCompanyId).Select(c => c.DisplayName).FirstOrDefault());
    private Expression<Func<Connection, ConnectionView>> ConnectionProjection =>
        x => new(x.ConnectionId, x.CompanyAId, x.CompanyBId, x.RequestedByCompanyId, x.Status, x.RequestedAt, x.ConnectedAt, x.ClosedAt, x.Version, x.BlockedByCompanyId,
            db.Companies.Where(c => c.CompanyId == x.CompanyAId).Select(c => c.DisplayName).FirstOrDefault(),
            db.Companies.Where(c => c.CompanyId == x.CompanyBId).Select(c => c.DisplayName).FirstOrDefault());
    public Task<IntroductionView?> GetIntroductionViewAsync(Guid company, Guid id, CancellationToken ct) =>
        OwnIntroductions(company).Where(x => x.IntroductionId == id).Select(IntroductionProjection).SingleOrDefaultAsync(ct);
    public Task<PagedResult<IntroductionView>> ListIntroductionsAsync(Guid company, string? status, int page, int size, CancellationToken ct)
    {
        var query = OwnIntroductions(company);
        if (status is not null) query = query.Where(x => x.Status == status);
        return PageAsync(query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.IntroductionId).Select(IntroductionProjection), page, size, ct);
    }
    public Task<PagedResult<ConnectionView>> ListConnectionsAsync(Guid company, string? status, int page, int size, CancellationToken ct, string? direction = null)
    {
        var query = OwnConnections(company);
        if (direction == "INCOMING") query = query.Where(x => x.RequestedByCompanyId != company);
        if (direction == "OUTGOING") query = query.Where(x => x.RequestedByCompanyId == company);
        if (status is not null) query = query.Where(x => x.Status == status);
        return PageAsync(query.OrderByDescending(x => x.RequestedAt).ThenBy(x => x.ConnectionId).Select(ConnectionProjection), page, size, ct);
    }
    public async Task<ConnectionDetailView?> GetConnectionViewAsync(Guid company, Guid id, int page, int size, CancellationToken ct)
    {
        var connection = await OwnConnections(company).Where(x => x.ConnectionId == id).Select(ConnectionProjection).SingleOrDefaultAsync(ct);
        if (connection is null) return null;
        var contexts = db.ConnectionContexts.AsNoTracking().Where(x => x.ConnectionId == id)
            .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.ConnectionContextId)
            .Select(x => new ConnectionContextView(x.ConnectionContextId, x.ConnectionId, x.TenantId, x.SourceType, x.SourceRefId, x.CreatedAt));
        // Provenance metadata only, never the body of a currently hidden referenced object.
        return new(connection, await PageAsync(contexts, page, size, ct));
    }
    public async Task<PagedResult<ConnectionHistoryView>?> HistoryAsync(Guid company, Guid id, int page, int size, CancellationToken ct)
    {
        if (!await OwnConnections(company).AnyAsync(x => x.ConnectionId == id, ct)) return null;
        var query = db.ConnectionHistories.AsNoTracking().Where(x => x.ConnectionId == id)
            .OrderByDescending(x => x.OccurredAt).ThenBy(x => x.ConnectionHistoryId)
            .Select(x => new ConnectionHistoryView(x.ConnectionHistoryId, x.ConnectionId, x.FromStatus, x.ToStatus,
                x.ChangedByAccountId, x.Reason, x.OccurredAt,
                db.BusinessCards.Where(c => c.OwnerAccountId == x.ChangedByAccountId && c.Status == "ACTIVE" &&
                    OwnConnections(company).Any(connection => connection.ConnectionId == id && (connection.CompanyAId == c.CompanyId || connection.CompanyBId == c.CompanyId)))
                    .OrderByDescending(c => c.IssuedAt).Select(c => c.DisplayName).FirstOrDefault()));
        return await PageAsync(query, page, size, ct);
    }
    public Task<PagedResult<InteractionView>> InteractionsAsync(Guid company, int page, int size, CancellationToken ct)
    {
        var own = OwnConnections(company);
        var introductions = OwnIntroductions(company).Select(x => new
        {
            EntryId = x.IntroductionId,
            Kind = "INTRODUCTION",
            ResourceId = x.IntroductionId,
            OccurredAt = x.CreatedAt,
            Status = (string?)x.Status,
            TenantId = (Guid?)null,
            SourceType = (string?)null,
            SourceRefId = (Guid?)null
        });
        var requests = own.Select(x => new
        {
            EntryId = x.ConnectionId,
            Kind = "CONNECTION_REQUEST",
            ResourceId = x.ConnectionId,
            OccurredAt = x.RequestedAt,
            Status = (string?)"PENDING",
            TenantId = (Guid?)null,
            SourceType = (string?)null,
            SourceRefId = (Guid?)null
        });
        var contexts = db.ConnectionContexts.AsNoTracking().Where(x => own.Any(c => c.ConnectionId == x.ConnectionId))
            .Select(x => new
            {
                EntryId = x.ConnectionContextId,
                Kind = "CONNECTION_CONTEXT",
                ResourceId = x.ConnectionId,
                OccurredAt = x.CreatedAt,
                Status = (string?)null,
                x.TenantId,
                SourceType = (string?)x.SourceType,
                x.SourceRefId
            });
        var history = db.ConnectionHistories.AsNoTracking().Where(x => x.FromStatus != null && own.Any(c => c.ConnectionId == x.ConnectionId))
            .Select(x => new
            {
                EntryId = x.ConnectionHistoryId,
                Kind = "CONNECTION_TRANSITION",
                ResourceId = x.ConnectionId,
                x.OccurredAt,
                Status = (string?)x.ToStatus,
                TenantId = (Guid?)null,
                SourceType = (string?)null,
                SourceRefId = (Guid?)null
            });
        // CONCAT/UNION ALL, filtering, ordering, count and pagination stay in the database.
        var meetings = db.Meetings.AsNoTracking().Where(x => own.Any(c => c.ConnectionId == x.ConnectionId));
        var milestones = db.MeetingHistories.AsNoTracking().Where(x => meetings.Any(m => m.MeetingId == x.MeetingId))
            .Select(x => new
            {
                EntryId = x.MeetingHistoryId,
                Kind = "MEETING_EVENT",
                ResourceId = x.MeetingId,
                x.OccurredAt,
                Status = (string?)x.EventType,
                TenantId = (Guid?)null,
                SourceType = (string?)null,
                SourceRefId = (Guid?)null
            });
        var outcomes = db.ConnectionOutcomes.AsNoTracking().Where(x => own.Any(c => c.ConnectionId == x.ConnectionId));
        var reports = outcomes.Select(x => new
        {
            EntryId = x.ConnectionOutcomeId,
            Kind = "CONNECTION_OUTCOME",
            ResourceId = x.ConnectionOutcomeId,
            OccurredAt = x.ReportedAt,
            Status = (string?)x.OutcomeType,
            TenantId = (Guid?)null,
            SourceType = (string?)null,
            SourceRefId = (Guid?)null
        });
        var confirmations = db.OutcomeConfirmations.AsNoTracking().Where(x => outcomes.Any(o => o.ConnectionOutcomeId == x.ConnectionOutcomeId))
            .Select(x => new
            {
                EntryId = x.OutcomeConfirmationId,
                Kind = "OUTCOME_CONFIRMATION",
                ResourceId = x.ConnectionOutcomeId,
                OccurredAt = x.ConfirmedAt,
                Status = (string?)x.Status,
                TenantId = (Guid?)null,
                SourceType = (string?)null,
                SourceRefId = (Guid?)null
            });
        var query = introductions.Concat(requests).Concat(contexts).Concat(history).Concat(milestones).Concat(reports).Concat(confirmations)
            .OrderByDescending(x => x.OccurredAt).ThenBy(x => x.Kind).ThenBy(x => x.EntryId);
        return PageAsync(query.Select(x => new InteractionView(x.EntryId, x.Kind, x.ResourceId, x.OccurredAt,
            x.Status, x.TenantId, x.SourceType, x.SourceRefId)), page, size, ct);
    }
    private static async Task<PagedResult<T>> PageAsync<T>(IQueryable<T> query, int page, int size, CancellationToken ct)
    {
        var count = await query.CountAsync(ct);
        var items = await query.Skip(new Pagination(page, size).Offset).Take(size).ToListAsync(ct);
        return new(items, page, size, count);
    }
}
