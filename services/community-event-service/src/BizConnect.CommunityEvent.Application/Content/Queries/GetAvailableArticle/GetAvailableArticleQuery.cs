using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Content.Queries.GetAvailableArticle;

public sealed record GetAvailableArticleQuery(Guid TenantId, Guid Id) : IRequest<ArticleResponse>;

public sealed class GetAvailableArticleQueryHandler(
    IContentRepository repository, ContentPreparation preparation) : IRequestHandler<GetAvailableArticleQuery, ArticleResponse>
{
    public async Task<ArticleResponse> Handle(GetAvailableArticleQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        var accountId = preparation.ConsumerAccount();
        var article = await repository.FindArticleAsync(tenantId, id, ct) ?? throw new NotFoundException();
        if (article.Status != ArticleStatus.PUBLISHED) throw new NotFoundException();
        var context = ContentReadPolicy.NeedsVerification(article)
            ? await preparation.Reader(tenantId, accountId, ct) : ContentReaderContext.AccountOnly(tenantId, accountId);
        if (!ContentReadPolicy.CanRead(article, context)) throw new NotFoundException();
        return ArticleResponse.From(article);
    }
}
