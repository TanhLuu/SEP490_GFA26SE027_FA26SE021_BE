using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.ResolveContentReader;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.ReadArticle;
public sealed class ReadArticleQueryHandler(ISender sender, IContentStore articles, ICommunityAccessAuthorizer access, ICurrentActor actor) : IRequestHandler<ReadArticleQuery, Article>
{
    public async Task<Article> Handle(ReadArticleQuery request, CancellationToken ct)
    {
        var tenant = request.Tenant;
        var id = request.Id;
        var management = request.Management;
        var anonymous = request.Anonymous;
        if (management)
            access.EnsureTenantPermission(tenant, CommunityPermissions.CONTENT_READ);
        else if (!anonymous)
            ContentRules.ConsumerAccount(actor);
        var article = await articles.FindArticleAsync(tenant, id, ct) ?? throw new NotFoundException();
        if (management)
            return article;
        if (anonymous)
        {
            if (article.Status != ArticleStatus.PUBLISHED || article.Visibility != ContentVisibility.PUBLIC)
                throw new NotFoundException();
        }
        else
        {
            var reader = ContentReadPolicy.NeedsVerification(article) ? await sender.Send(new ResolveContentReaderQuery(tenant, ContentRules.ConsumerAccount(actor)), ct) : ContentReaderContext.AccountOnly(tenant, ContentRules.ConsumerAccount(actor));
            if (!ContentReadPolicy.CanRead(article, reader))
                throw new NotFoundException();
        }

        return article;
    }
}
