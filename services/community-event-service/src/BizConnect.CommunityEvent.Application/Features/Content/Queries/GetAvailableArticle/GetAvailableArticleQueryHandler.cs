using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.ResolveContentReader;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetAvailableArticle;
public sealed class GetAvailableArticleQueryHandler(ISender sender, IContentStore repository, ICurrentActor actor) : IRequestHandler<GetAvailableArticleQuery, ArticleResponse>
{
    public async Task<ArticleResponse> Handle(GetAvailableArticleQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        var accountId = ContentRules.ConsumerAccount(actor);
        var article = await repository.FindArticleAsync(tenantId, id, ct) ?? throw new NotFoundException();
        if (article.Status != ArticleStatus.PUBLISHED)
            throw new NotFoundException();
        var context = ContentReadPolicy.NeedsVerification(article) ? await sender.Send(new ResolveContentReaderQuery(tenantId, accountId), ct) : ContentReaderContext.AccountOnly(tenantId, accountId);
        if (!ContentReadPolicy.CanRead(article, context))
            throw new NotFoundException();
        return ArticleResponse.From(article);
    }
}
