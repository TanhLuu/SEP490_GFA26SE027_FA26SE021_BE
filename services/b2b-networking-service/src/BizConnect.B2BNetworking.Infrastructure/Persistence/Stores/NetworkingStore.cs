using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using System.Linq.Expressions;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

public sealed class NetworkingStore(B2BNetworkingDbContext db) : INetworkingStore
{
    public Task<BusinessIntroduction?> GetIntroductionAsync(Guid id, CancellationToken ct) =>
        db.BusinessIntroductions.SingleOrDefaultAsync(x => x.IntroductionId == id, ct);
    public void Add(BusinessIntroduction introduction) => db.BusinessIntroductions.Add(introduction);
    public Task<Connection?> FindPairAsync(CompanyPair pair, CancellationToken ct) =>
        db.Connections.SingleOrDefaultAsync(x => x.CompanyAId == pair.CompanyAId && x.CompanyBId == pair.CompanyBId, ct);
    public Task<Connection?> GetConnectionAsync(Guid company, Guid id, CancellationToken ct) =>
        db.Connections.SingleOrDefaultAsync(x => x.ConnectionId == id && (x.CompanyAId == company || x.CompanyBId == company), ct);
    public void Add(Connection connection) => db.Connections.Add(connection);
    public async Task<bool> IsCurrentUnblockByAsync(Connection connection, Guid account, CancellationToken ct)
    {
        if (connection.Status != ConnectionStatus.CLOSED || connection.ClosedAt is null) return false;
        // Use the persisted private transition and IAM-confirmed actor. A prior unblock must
        // never waive the waiting period for a later normal close, decline or withdrawal.
        var currentClose = db.ConnectionHistories.AsNoTracking().Where(h =>
            h.ConnectionId == connection.ConnectionId && h.ToStatus == ConnectionStatus.CLOSED && h.OccurredAt >= connection.ClosedAt);
        var closes = await currentClose.Take(2).ToArrayAsync(ct);
        if (closes.Length != 1) return false;
        var close = closes[0];
        if (close.FromStatus == ConnectionStatus.BLOCKED) return close.ChangedByAccountId == account;
        if (close.FromStatus != ConnectionStatus.CONNECTED) return false;
        // Compatibility only: the retired implementation restored CONNECTED on unblock.
        // Its immediate successor close can still permit the actual unblocker to invite,
        // provided no new chat/meeting activity occurred in that obsolete restored state.
        var previous = await db.ConnectionHistories.AsNoTracking()
            .Where(h => h.ConnectionId == connection.ConnectionId && h.OccurredAt < close.OccurredAt)
            .OrderByDescending(h => h.OccurredAt).ThenByDescending(h => h.ConnectionHistoryId).FirstOrDefaultAsync(ct);
        if (previous is null || previous.FromStatus != ConnectionStatus.BLOCKED || previous.ToStatus != ConnectionStatus.CONNECTED
            || previous.ChangedByAccountId != account) return false;
        return !await db.Messages.AnyAsync(m => m.SentAt >= previous.OccurredAt &&
                db.Conversations.Any(c => c.ConnectionId == connection.ConnectionId && c.ConversationId == m.ConversationId), ct)
            && !await db.Meetings.AnyAsync(m => m.ConnectionId == connection.ConnectionId && m.CreatedAt >= previous.OccurredAt, ct);
    }
    public Task<bool> HasContextAsync(Guid connection, Guid tenant, string source, Guid? reference, CancellationToken ct)
    {
        var type = DomainEnum.TryParse<ConnectionSourceType>(source, out var parsed) ? parsed : throw new ArgumentException("Unknown source.", nameof(source));
        return db.ConnectionContexts.AnyAsync(x => x.ConnectionId == connection && x.TenantId == tenant &&
            x.SourceType == type && x.SourceRefId == reference, ct);
    }
    public void Add(ConnectionContext context) => db.ConnectionContexts.Add(context);
    public void Add(ConnectionHistory history) => db.ConnectionHistories.Add(history);
    private IQueryable<BusinessIntroduction> OwnIntroductions(Guid company) =>
        db.BusinessIntroductions.AsNoTracking().Where(x => x.FromCompanyId == company || x.ToCompanyId == company ||
            x.IntroducerType == IntroducerType.BUSINESS && x.IntroducerId == company);
    private IQueryable<Connection> OwnConnections(Guid company) =>
        db.Connections.AsNoTracking().Where(x => x.CompanyAId == company || x.CompanyBId == company);
    private Expression<Func<BusinessIntroduction, IntroductionView>> IntroductionProjection =>
        x => new(x.IntroductionId, x.IntroducerType.ToString(), x.IntroducerId, x.FromCompanyId, x.ToCompanyId,
            x.BusinessNeedId, x.Message, x.Status.ToString(), x.CreatedAt,
            db.Companies.Where(c => c.CompanyId == x.FromCompanyId).Select(c => c.DisplayName).FirstOrDefault(),
            db.Companies.Where(c => c.CompanyId == x.ToCompanyId).Select(c => c.DisplayName).FirstOrDefault());
    private Expression<Func<Connection, ConnectionView>> ConnectionProjection =>
        x => new(x.ConnectionId, x.CompanyAId, x.CompanyBId, x.RequestedByCompanyId, x.Status.ToString(), x.RequestedAt, x.ConnectedAt,
            x.Status == ConnectionStatus.CLOSED && db.ConnectionHistories.Any(h => h.ConnectionId == x.ConnectionId &&
                h.FromStatus == ConnectionStatus.BLOCKED && h.ToStatus == ConnectionStatus.CLOSED && h.OccurredAt >= x.ClosedAt)
                && !db.ConnectionHistories.Any(h => h.ConnectionId == x.ConnectionId && h.ToStatus == ConnectionStatus.CLOSED &&
                    h.FromStatus != ConnectionStatus.BLOCKED && h.OccurredAt >= x.ClosedAt) ? null : x.ClosedAt,
            x.Version, x.BlockedByCompanyId,
            db.Companies.Where(c => c.CompanyId == x.CompanyAId).Select(c => c.DisplayName).FirstOrDefault(),
            db.Companies.Where(c => c.CompanyId == x.CompanyBId).Select(c => c.DisplayName).FirstOrDefault(), null, null, null,
            db.Messages.Where(m => db.Conversations.Any(c => c.ConnectionId == x.ConnectionId && c.ConversationId == m.ConversationId))
                .Select(m => (DateTimeOffset?)m.SentAt).Max());
    public Task<IntroductionView?> GetIntroductionViewAsync(Guid company, Guid id, CancellationToken ct) =>
        OwnIntroductions(company).Where(x => x.IntroductionId == id).Select(IntroductionProjection).SingleOrDefaultAsync(ct);
    public Task<PagedResult<IntroductionView>> ListIntroductionsAsync(Guid company, string? status, int page, int size, CancellationToken ct)
    {
        var query = OwnIntroductions(company);
        if (status is not null)
        {
            var exact = DomainEnum.TryParse<IntroductionStatus>(status, out var parsed) ? parsed : throw new ArgumentException("Unvalidated filter.", nameof(status));
            query = query.Where(x => x.Status == exact);
        }
        return PageAsync(query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.IntroductionId).Select(IntroductionProjection), page, size, ct);
    }
    public async Task<PagedResult<ConnectionView>> ListConnectionsAsync(Guid company, string? status, int page, int size, CancellationToken ct, string? direction = null, string? keyword = null, Guid? tenantId = null, bool messaging = false)
    {
        var query = OwnConnections(company);
        if (direction == "INCOMING") query = query.Where(x => x.RequestedByCompanyId != company);
        if (direction == "OUTGOING") query = query.Where(x => x.RequestedByCompanyId == company);
        if (status == ConnectionPrivacy.Unavailable) query = query.Where(x => x.Status == ConnectionStatus.BLOCKED && x.BlockedByCompanyId != company);
        else if (status == nameof(ConnectionStatus.BLOCKED)) query = query.Where(x => x.Status == ConnectionStatus.BLOCKED && x.BlockedByCompanyId == company);
        else if (status is not null)
        {
            var exact = DomainEnum.TryParse<ConnectionStatus>(status, out var parsed) ? parsed : throw new ArgumentException("Unvalidated filter.", nameof(status));
            query = query.Where(x => x.Status == exact);
        }
        if (messaging) query = query.Where(x => x.Status == ConnectionStatus.CONNECTED || x.Status == ConnectionStatus.BLOCKED || db.Conversations.Any(c => c.ConnectionId == x.ConnectionId));
        if (tenantId is { } tenant) query = query.Where(x => db.ConnectionContexts.Any(c => c.ConnectionId == x.ConnectionId && c.TenantId == tenant));
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var term = keyword.Trim().ToLowerInvariant();
            query = query.Where(x => db.Companies.Any(c => c.CompanyId == (x.CompanyAId == company ? x.CompanyBId : x.CompanyAId) &&
                (c.DisplayName.ToLower().Contains(term) || db.Industries.Any(i => i.CompanyId == c.CompanyId && i.IndustryName.ToLower().Contains(term)))));
        }
        var ordered = messaging
            ? query.OrderByDescending(x => db.Messages.Where(m => db.Conversations.Any(c => c.ConnectionId == x.ConnectionId && c.ConversationId == m.ConversationId))
                .Select(m => (DateTimeOffset?)m.SentAt).Max() ?? x.ConnectedAt ?? x.RequestedAt).ThenBy(x => x.ConnectionId)
            : query.OrderByDescending(x => x.RequestedAt).ThenBy(x => x.ConnectionId);
        var result = await PageAsync(ordered.Select(ConnectionProjection), page, size, ct);
        return result with { Items = await EnrichConnectionsAsync(result.Items, company, ct) };
    }
    private async Task<IReadOnlyList<ConnectionView>> EnrichConnectionsAsync(IReadOnlyList<ConnectionView> rows, Guid own, CancellationToken ct)
    {
        var ids = rows.Select(x => x.ConnectionId).ToArray();
        var partners = rows.Select(x => x.CompanyAId == own ? x.CompanyBId : x.CompanyAId).ToArray();
        var industries = await db.Industries.AsNoTracking().Where(i => partners.Contains(i.CompanyId)).OrderBy(i => i.IndustryName).ToListAsync(ct);
        var contexts = await db.ConnectionContexts.AsNoTracking().Where(c => ids.Contains(c.ConnectionId) && c.TenantId != null).ToListAsync(ct);
        var invitations = await db.ConnectionHistories.AsNoTracking().Where(h => ids.Contains(h.ConnectionId) && h.ToStatus == ConnectionStatus.PENDING)
            .OrderByDescending(h => h.OccurredAt).ThenByDescending(h => h.ConnectionHistoryId).ToListAsync(ct);
        return rows.Select(x => ConnectionPrivacy.ForViewer(x with
        {
            PartnerIndustries = industries.Where(i => i.CompanyId == (x.CompanyAId == own ? x.CompanyBId : x.CompanyAId)).Select(i => new IndustryView(i.IndustryId, i.IndustryName)).ToArray(),
            TenantIds = contexts.Where(c => c.ConnectionId == x.ConnectionId).Select(c => c.TenantId!.Value).Distinct().Order().ToArray(),
            RequestMessage = invitations.FirstOrDefault(h => h.ConnectionId == x.ConnectionId)?.Reason
        }, own)).ToArray();
    }
    public async Task<ConnectionDetailView?> GetConnectionViewAsync(Guid company, Guid id, int page, int size, CancellationToken ct)
    {
        var connection = await OwnConnections(company).Where(x => x.ConnectionId == id).Select(ConnectionProjection).SingleOrDefaultAsync(ct);
        if (connection is null) return null;
        var contexts = db.ConnectionContexts.AsNoTracking().Where(x => x.ConnectionId == id)
            .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.ConnectionContextId)
            .Select(x => new ConnectionContextView(x.ConnectionContextId, x.ConnectionId, x.TenantId, x.SourceType.ToString(), x.SourceRefId, x.CreatedAt));
        // Provenance metadata only, never the body of a currently hidden referenced object.
        return new((await EnrichConnectionsAsync([connection], company, ct))[0], await PageAsync(contexts, page, size, ct));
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
            // Spelled as CASE so the UNION ALL stays in the database (enum ToString() would be evaluated on the client).
            Status = (string?)(x.Status == IntroductionStatus.PROPOSED ? "PROPOSED" : x.Status == IntroductionStatus.SENT ? "SENT"
                : x.Status == IntroductionStatus.ACCEPTED ? "ACCEPTED" : x.Status == IntroductionStatus.DECLINED ? "DECLINED" : "EXPIRED"),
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
                SourceType = (string?)(x.SourceType == ConnectionSourceType.BUSINESS_NEED ? "BUSINESS_NEED"
                    : x.SourceType == ConnectionSourceType.INTRODUCTION ? "INTRODUCTION" : x.SourceType == ConnectionSourceType.EVENT ? "EVENT" : "DIRECT"),
                x.SourceRefId
            });
        var history = db.ConnectionHistories.AsNoTracking().Where(x => x.FromStatus != null && x.FromStatus != ConnectionStatus.BLOCKED && x.ToStatus != ConnectionStatus.BLOCKED && own.Any(c => c.ConnectionId == x.ConnectionId))
            .Select(x => new
            {
                EntryId = x.ConnectionHistoryId,
                Kind = "CONNECTION_TRANSITION",
                ResourceId = x.ConnectionId,
                x.OccurredAt,
                Status = (string?)(x.ToStatus == ConnectionStatus.PENDING ? "PENDING" : x.ToStatus == ConnectionStatus.CONNECTED ? "CONNECTED"
                    : x.ToStatus == ConnectionStatus.DECLINED ? "DECLINED" : x.ToStatus == ConnectionStatus.BLOCKED ? "BLOCKED"
                    : x.ToStatus == ConnectionStatus.CLOSED ? "CLOSED" : "CANCELLED"),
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
        var query = introductions.Concat(requests).Concat(contexts).Concat(history).Concat(milestones)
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
