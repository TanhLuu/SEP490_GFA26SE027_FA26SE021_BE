using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.ReadArticle;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleStatistics;
/// <summary>
/// Readers are any accounts allowed to open the article, so there is no member-based rate: the members of today are
/// not the group that read it.
/// </summary>
public sealed class GetArticleStatisticsQueryHandler(ISender sender, IArticleReadStore articlePort2) : IRequestHandler<GetArticleStatisticsQuery, ArticleStatistics>
{
    public async Task<ArticleStatistics> Handle(GetArticleStatisticsQuery request, CancellationToken ct)
    {
        await sender.Send(new ReadArticleQuery(request.Tenant, request.ArticleId, true, false), ct);
        return await articlePort2.StatisticsAsync(request.ArticleId, ct);
    }
}
