using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using System.Linq.Expressions;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

public sealed class NetworkingStore(B2BNetworkingDbContext db, IClock clock, NetworkingOptions options) : INetworkingStore
{
    public Task<BusinessIntroduction?> GetIntroductionAsync(Guid id, CancellationToken ct) =>
        db.BusinessIntroductions.SingleOrDefaultAsync(x => x.IntroductionId == id, ct);
    public void Add(BusinessIntroduction introduction) => db.BusinessIntroductions.Add(introduction);
    public Task<Connection?> FindPairAsync(CompanyPair pair, CancellationToken ct) =>
        db.Connections.SingleOrDefaultAsync(x => x.CompanyAId == pair.CompanyAId && x.CompanyBId == pair.CompanyBId, ct);
    public Task<Connection?> GetConnectionAsync(Guid company, Guid id, CancellationToken ct) =>
        db.Connections.SingleOrDefaultAsync(x => x.ConnectionId == id && (x.CompanyAId == company || x.CompanyBId == company), ct);
    public void Add(Connection connection) => db.Connections.Add(connection);
    public Task<ConnectionContext?> InvitationSourceAsync(Connection connection, CancellationToken ct) =>
        // Older invitations saved the context a little after the request. Never reuse a prior invitation's source.
        db.ConnectionContexts.AsNoTracking()
            .Where(x => x.ConnectionId == connection.ConnectionId && x.CreatedAt >= connection.RequestedAt)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.ConnectionContextId).FirstOrDefaultAsync(ct);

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
    public async Task<PagedResult<ConnectionView>> ListConnectionsAsync(Guid company, string? status, int page, int size, CancellationToken ct, string? direction = null, string? keyword = null, Guid? tenantId = null, bool messaging = false, Guid? account = null)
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
            var term = AccentSearch.Term(keyword);
            query = query.Where(x => db.Companies.Any(c => c.CompanyId == (x.CompanyAId == company ? x.CompanyBId : x.CompanyAId) &&
                (B2BNetworkingDbContext.Translate(c.DisplayName, AccentSearch.Accents, AccentSearch.Plain).ToLower().Contains(term) ||
                    db.Industries.Any(i => i.CompanyId == c.CompanyId && B2BNetworkingDbContext.Translate(i.IndustryName, AccentSearch.Accents, AccentSearch.Plain).ToLower().Contains(term)))));
        }
        // Partners and conversations: the latest message first, so a new reply is never buried.
        var ordered = messaging || status == nameof(ConnectionStatus.CONNECTED)
            ? query.OrderByDescending(x => db.Messages.Where(m => db.Conversations.Any(c => c.ConnectionId == x.ConnectionId && c.ConversationId == m.ConversationId))
                .Select(m => (DateTimeOffset?)m.SentAt).Max() ?? x.ConnectedAt ?? x.RequestedAt).ThenBy(x => x.ConnectionId)
            : query.OrderByDescending(x => x.RequestedAt).ThenBy(x => x.ConnectionId);
        var result = await PageAsync(ordered.Select(ConnectionProjection), page, size, ct);
        return result with { Items = await EnrichConnectionsAsync(result.Items, company, ct, account) };
    }
    private async Task<IReadOnlyList<ConnectionView>> EnrichConnectionsAsync(IReadOnlyList<ConnectionView> rows, Guid own, CancellationToken ct, Guid? account = null)
    {
        var ids = rows.Select(x => x.ConnectionId).ToArray();
        var now = clock.UtcNow;
        var counts = await db.Meetings.Where(x => ids.Contains(x.ConnectionId) && x.StartsAt > now &&
                (x.Status == MeetingStatus.PROPOSED || x.Status == MeetingStatus.CONFIRMED))
            .GroupBy(x => x.ConnectionId).Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count, ct);
        var partners = rows.Select(x => x.CompanyAId == own ? x.CompanyBId : x.CompanyAId).ToArray();
        var industries = await db.Industries.AsNoTracking().Where(i => partners.Contains(i.CompanyId)).OrderBy(i => i.IndustryName).ToListAsync(ct);
        var contexts = await db.ConnectionContexts.AsNoTracking().Where(c => ids.Contains(c.ConnectionId) && c.TenantId != null).ToListAsync(ct);
        var invitations = await db.ConnectionHistories.AsNoTracking().Where(h => ids.Contains(h.ConnectionId) && h.ToStatus == ConnectionStatus.PENDING)
            .OrderByDescending(h => h.OccurredAt).ThenByDescending(h => h.ConnectionHistoryId).ToListAsync(ct);
        var unread = account is { } reader ? await UnreadAsync(rows, own, reader, ct) : [];
        var posts = await SourcePostTitlesAsync(rows, contexts, own, now, ct);
        return rows.Select(x => ConnectionPrivacy.ForViewer(x with
        {
            UpcomingMeetingCount = counts.GetValueOrDefault(x.ConnectionId),
            UnreadCount = unread.GetValueOrDefault(x.ConnectionId),
            SourcePostTitle = posts.GetValueOrDefault(x.ConnectionId),
            PartnerIndustries = industries.Where(i => i.CompanyId == (x.CompanyAId == own ? x.CompanyBId : x.CompanyAId)).Select(i => new IndustryView(i.IndustryId, i.IndustryName)).ToArray(),
            TenantIds = contexts.Where(c => c.ConnectionId == x.ConnectionId).Select(c => c.TenantId!.Value).Distinct().Order().ToArray(),
            RequestMessage = invitations.FirstOrDefault(h => h.ConnectionId == x.ConnectionId)?.Reason
        }, own)).ToArray();
    }
    /// <summary>Partner messages after the last one this account read (or cleared). Reading a chat marks only the page
    /// shown, so everything before a read message counts as read.</summary>
    private Task<Dictionary<Guid, int>> UnreadAsync(IReadOnlyList<ConnectionView> rows, Guid own, Guid account, CancellationToken ct)
    {
        var live = rows.Where(x => x.Status == nameof(ConnectionStatus.CONNECTED)).Select(x => x.ConnectionId).ToArray();
        return db.Conversations.AsNoTracking().Where(c => live.Contains(c.ConnectionId)).Select(c => new
        {
            c.ConnectionId,
            Count = db.Messages.Count(m => m.ConversationId == c.ConversationId && m.SenderCompanyId != own &&
                m.Sequence > (db.ConversationHistoryClears.Where(h => h.AccountId == account && h.ConversationId == c.ConversationId)
                    .Max(h => (long?)h.ThroughSequence) ?? 0) &&
                m.Sequence > (db.Messages.Where(r => r.ConversationId == c.ConversationId &&
                    db.MessageReceipts.Any(x => x.MessageId == r.MessageId && x.RecipientAccountId == account && x.ReadAt != null))
                    .Max(r => (long?)r.Sequence) ?? 0))
        }).ToDictionaryAsync(x => x.ConnectionId, x => x.Count, ct);
    }
    /// <summary>Titles for waiting invitations only: the viewer's own post, or one that is still published.</summary>
    private async Task<Dictionary<Guid, string>> SourcePostTitlesAsync(IReadOnlyList<ConnectionView> rows,
        IReadOnlyList<ConnectionContext> contexts, Guid own, DateTimeOffset now, CancellationToken ct)
    {
        var sources = rows.Where(x => x.Status == nameof(ConnectionStatus.PENDING))
            .Select(x => contexts.Where(c => c.ConnectionId == x.ConnectionId && c.CreatedAt >= x.RequestedAt)
                .OrderBy(c => c.CreatedAt).ThenBy(c => c.ConnectionContextId).FirstOrDefault())
            .Where(c => c is { SourceType: ConnectionSourceType.BUSINESS_NEED, SourceRefId: not null })
            .ToDictionary(c => c!.ConnectionId, c => c!.SourceRefId!.Value);
        if (sources.Count == 0) return [];
        var needs = sources.Values.Distinct().ToArray();
        var titles = await db.BusinessNeeds.AsNoTracking().Where(n => needs.Contains(n.BusinessNeedId) &&
                (n.CompanyId == own || n.Status == BusinessNeedStatus.ACTIVE && n.ExpiresAt > now))
            .Select(n => new { n.BusinessNeedId, n.Title }).ToDictionaryAsync(n => n.BusinessNeedId, n => n.Title, ct);
        return sources.Where(s => titles.ContainsKey(s.Value)).ToDictionary(s => s.Key, s => titles[s.Value]);
    }
    public async Task<ConnectionDetailView?> GetConnectionViewAsync(Guid company, Guid id, int page, int size, CancellationToken ct)
    {
        var connection = await OwnConnections(company).Where(x => x.ConnectionId == id).Select(ConnectionProjection).SingleOrDefaultAsync(ct);
        if (connection is null) return null;
        var contexts = db.ConnectionContexts.AsNoTracking().Where(x => x.ConnectionId == id)
            .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.ConnectionContextId)
            .Select(x => new ConnectionContextView(x.ConnectionContextId, x.ConnectionId, x.TenantId, x.SourceType.ToString(), x.SourceRefId, x.CreatedAt));
        // Provenance metadata only, never the body of a currently hidden referenced object.
        var detail = (await EnrichConnectionsAsync([connection], company, ct))[0];
        if (detail.Status is "CLOSED" or "DECLINED" or "CANCELLED")
        {
            var raw = await db.Connections.AsNoTracking().SingleAsync(x => x.ConnectionId == id, ct);
            var partner = raw.CompanyAId == company ? raw.CompanyBId : raw.CompanyAId;
            detail = detail with { SharedTenantIds = await db.SharedTenants(company, partner).ToArrayAsync(ct) };
            if (raw.RetryAt(company, TimeSpan.FromSeconds(options.RetryCooldownSeconds)) is { } retryAt &&
                retryAt > clock.UtcNow)
                detail = detail with { RetryAt = retryAt };
        }
        return new(detail, await PageAsync(contexts, page, size, ct));
    }
    private static async Task<PagedResult<T>> PageAsync<T>(IQueryable<T> query, int page, int size, CancellationToken ct)
    {
        var count = await query.CountAsync(ct);
        var items = await query.Skip(new Pagination(page, size).Offset).Take(size).ToListAsync(ct);
        return new(items, page, size, count);
    }
}
