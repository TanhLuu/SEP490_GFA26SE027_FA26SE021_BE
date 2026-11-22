using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.ResolveContentReader;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetAvailableArticles;
public sealed class GetAvailableArticlesQueryHandler(ISender sender, IContentStore repository, ICurrentActor actor) : IRequestHandler<GetAvailableArticlesQuery, PageResult<ArticleSummary>>
{
    public async Task<PageResult<ArticleSummary>> Handle(GetAvailableArticlesQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var query = message.Query;
        var accountId = ContentRules.ConsumerAccount(actor);
        var page = query.Validate(true);
        var context = await repository.NeedsReaderVerificationAsync(tenantId, query, ct) ? await sender.Send(new ResolveContentReaderQuery(tenantId, accountId), ct) : ContentReaderContext.AccountOnly(tenantId, accountId);
        return await repository.ArticlesAsync(tenantId, query, page, context, ct);
    }
}
