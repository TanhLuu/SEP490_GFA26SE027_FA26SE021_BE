using BizConnect.B2BNetworking.Domain;

namespace BizConnect.B2BNetworking.Application.Insights;

public static class EngagementSignalQueries
{
    // Historical first publication counts once even after pause/close; private and unrelated tenant posts never count.
    public static IQueryable<Guid> PublishedPosts(IQueryable<BusinessNeed> posts, Guid tenant, Guid company,
        DateTimeOffset start, DateTimeOffset end) =>
        posts.Where(x => x.CompanyId == company && (x.NeedType == "BUY" || x.NeedType == "SELL") &&
            x.PublishedAt >= start && x.PublishedAt < end && x.Status != "DRAFT" &&
            (x.Visibility == "PUBLIC" || x.Visibility == "ASSOCIATION_SCOPED" || x.Visibility == "CROSS_ASSOCIATION_OPT_IN") &&
            x.Scopes.Any(s => s.TenantId == tenant && s.AddedAt <= x.PublishedAt))
            .Select(x => x.BusinessNeedId).Distinct();

    public static IQueryable<Guid> AcceptedConnections(IQueryable<Connection> connections, IQueryable<ConnectionContext> contexts,
        Guid tenant, Guid company, DateTimeOffset start, DateTimeOffset end) =>
        connections.Where(x => (x.CompanyAId == company || x.CompanyBId == company) &&
            x.ConnectedAt >= start && x.ConnectedAt < end &&
            contexts.Any(s => s.ConnectionId == x.ConnectionId && s.TenantId == tenant))
            .Select(x => x.ConnectionId).Distinct();
}
