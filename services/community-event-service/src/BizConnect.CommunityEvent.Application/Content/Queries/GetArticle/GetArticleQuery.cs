using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Content.Queries.GetArticle;

public sealed record GetArticleQuery(Guid TenantId, Guid Id) : IRequest<ArticleResponse>;

public sealed class GetArticleQueryHandler(
    IContentRepository repository, ICommunityAccessAuthorizer access) : IRequestHandler<GetArticleQuery, ArticleResponse>
{
    public async Task<ArticleResponse> Handle(GetArticleQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        access.EnsureTenantPermission(tenantId, CommunityPermissions.CONTENT_READ);
        return ArticleResponse.From(await repository.FindArticleAsync(tenantId, id, ct) ?? throw new NotFoundException());
    }
}
