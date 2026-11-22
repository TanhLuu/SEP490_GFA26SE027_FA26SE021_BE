using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Application.Features.Insights;

public static class EngagementSignalQueries
{
    // Historical first publication counts once even after pause/close; drafts and unrelated tenant posts never count.
    public static IQueryable<Guid> PublishedPosts(IQueryable<BusinessNeed> posts, Guid tenant, Guid company,
        DateTimeOffset start, DateTimeOffset end) =>
        posts.Where(x => x.CompanyId == company && (x.NeedType == NeedType.BUY || x.NeedType == NeedType.SELL) &&
            x.PublishedAt >= start && x.PublishedAt < end && x.Status != BusinessNeedStatus.DRAFT &&
            x.Scopes.Any(s => s.TenantId == tenant && s.AddedAt <= x.PublishedAt))
            .Select(x => x.BusinessNeedId).Distinct();

    public static IQueryable<Guid> AcceptedConnections(IQueryable<Connection> connections, IQueryable<ConnectionContext> contexts,
        Guid tenant, Guid company, DateTimeOffset start, DateTimeOffset end) =>
        connections.Where(x => (x.CompanyAId == company || x.CompanyBId == company) &&
            x.ConnectedAt >= start && x.ConnectedAt < end &&
            contexts.Any(s => s.ConnectionId == x.ConnectionId && s.TenantId == tenant && s.CreatedAt <= x.ConnectedAt))
            .Select(x => x.ConnectionId).Distinct();
}
