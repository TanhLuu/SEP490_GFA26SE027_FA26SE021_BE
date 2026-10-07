using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Content.Queries.GetArticles;

public sealed record GetArticlesQuery(Guid TenantId, ContentQuery Query) : IRequest<PageResult<ArticleSummary>>;

public sealed class GetArticlesQueryHandler(
    IContentRepository repository, ICommunityAccessAuthorizer access) : IRequestHandler<GetArticlesQuery, PageResult<ArticleSummary>>
{
    public Task<PageResult<ArticleSummary>> Handle(GetArticlesQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var query = message.Query;
        access.EnsureTenantPermission(tenantId, CommunityPermissions.CONTENT_READ);
        return repository.ArticlesAsync(tenantId, query, query.Validate(), null, ct);
    }
}
