using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.ReadArticle;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleRevisions;
public sealed class GetArticleRevisionsQueryHandler(ISender sender, IArticleRevisionStore articlePort1) : IRequestHandler<GetArticleRevisionsQuery, IReadOnlyList<ArticleRevisionSummary>>
{
    public async Task<IReadOnlyList<ArticleRevisionSummary>> Handle(GetArticleRevisionsQuery request, CancellationToken ct)
    {
        await sender.Send(new ReadArticleQuery(request.Tenant, request.ArticleId, true, false), ct);
        if (request.Page is < 1 or > 10000)
            throw new ArgumentException("Invalid page.");
        return await articlePort1.RevisionsAsync(request.ArticleId, request.Page, ct);
    }
}
