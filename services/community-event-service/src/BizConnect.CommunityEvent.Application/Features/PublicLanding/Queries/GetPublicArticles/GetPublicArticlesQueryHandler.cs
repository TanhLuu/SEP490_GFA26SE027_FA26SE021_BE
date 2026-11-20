using BizConnect.CommunityEvent.Application.Features.PublicLanding;
using MediatR;
using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Application.Features.PublicLanding.Queries.GetPublicArticles;
/// <summary>Anonymous news list of an association portal; like the landing content it is served from the shared read
/// cache (any committed write rotates the cache generation), so heavy public traffic does not hit the Articles table.</summary>
public sealed class GetPublicArticlesQueryHandler(IPublicLandingStore reader, BizConnect.Caching.IReadCache? cache = null) : IRequestHandler<GetPublicArticlesQuery, PageResult<PublicArticle>>
{
    public Task<PageResult<PublicArticle>> Handle(GetPublicArticlesQuery request, CancellationToken ct)
    {
        if (request.Page < 1 || request.Page > 1000000 || request.PageSize is < 1 or > 30)
            throw new ArgumentException("Trang phải từ 1 đến 1.000.000, mỗi trang từ 1 đến 30 bài viết.");
        return cache is null ? reader.ArticlesAsync(request.TenantId, request.Page, request.PageSize, ct)
            : cache.ReadAsync(request.TenantId.ToString("N"), "public-articles", new { request.TenantId, request.Page, request.PageSize }, 30,
                token => reader.ArticlesAsync(request.TenantId, request.Page, request.PageSize, token), ct);
    }
}
