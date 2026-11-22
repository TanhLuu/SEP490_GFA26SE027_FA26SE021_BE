using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticles;
public sealed class GetArticlesQueryHandler(IContentStore repository, ICommunityAccessAuthorizer access) : IRequestHandler<GetArticlesQuery, PageResult<ArticleSummary>>
{
    public Task<PageResult<ArticleSummary>> Handle(GetArticlesQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var query = message.Query;
        access.EnsureTenantPermission(tenantId, CommunityPermissions.CONTENT_READ);
        return repository.ArticlesAsync(tenantId, query, query.Validate(), null, ct);
    }
}
