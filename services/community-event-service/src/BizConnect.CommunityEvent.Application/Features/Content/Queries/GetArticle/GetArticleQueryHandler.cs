using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticle;
public sealed class GetArticleQueryHandler(IContentStore repository, ICommunityAccessAuthorizer access) : IRequestHandler<GetArticleQuery, ArticleResponse>
{
    public async Task<ArticleResponse> Handle(GetArticleQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        access.EnsureTenantPermission(tenantId, CommunityPermissions.CONTENT_READ);
        return ArticleResponse.From(await repository.FindArticleAsync(tenantId, id, ct) ?? throw new NotFoundException());
    }
}
