using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Content.Queries.GetAvailableArticles;

public sealed record GetAvailableArticlesQuery(Guid TenantId, ContentQuery Query) : IRequest<PageResult<ArticleSummary>>;

public sealed class GetAvailableArticlesQueryHandler(
    IContentRepository repository, ContentPreparation preparation) : IRequestHandler<GetAvailableArticlesQuery, PageResult<ArticleSummary>>
{
    public async Task<PageResult<ArticleSummary>> Handle(GetAvailableArticlesQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var query = message.Query;
        var accountId = preparation.ConsumerAccount();
        var page = query.Validate(true);
        var context = await repository.NeedsReaderVerificationAsync(tenantId, accountId, query, ct)
            ? await preparation.Reader(tenantId, accountId, ct) : ContentReaderContext.AccountOnly(tenantId, accountId);
        return await repository.ArticlesAsync(tenantId, query, page, context, ct);
    }
}
