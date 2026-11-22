using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.ReadArticle;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleStatistics;
public sealed class GetArticleStatisticsQueryHandler(ISender sender, IArticleReadStore articlePort2, IMemberOwnerDirectory members) : IRequestHandler<GetArticleStatisticsQuery, ArticleStatistics>
{
    public async Task<ArticleStatistics> Handle(GetArticleStatisticsQuery request, CancellationToken ct)
    {
        await sender.Send(new ReadArticleQuery(request.Tenant, request.ArticleId, true, false), ct);
        var statistics = await articlePort2.StatisticsAsync(request.ArticleId, ct);
        // The member count is a convenience for the read rate; the reader count stays available without it.
        return statistics with { MemberCount = await members.CountAsync(request.Tenant, ct) };
    }
}
