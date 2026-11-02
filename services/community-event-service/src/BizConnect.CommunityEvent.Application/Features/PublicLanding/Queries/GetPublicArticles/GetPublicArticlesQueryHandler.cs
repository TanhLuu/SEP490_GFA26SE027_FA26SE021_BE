using BizConnect.CommunityEvent.Application.Features.PublicLanding;
using MediatR;
using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Application.Features.PublicLanding.Queries.GetPublicArticles;
public sealed class GetPublicArticlesQueryHandler(IPublicLandingStore reader) : IRequestHandler<GetPublicArticlesQuery, PageResult<PublicArticle>>
{
    public Task<PageResult<PublicArticle>> Handle(GetPublicArticlesQuery request, CancellationToken ct)
    {
        if (request.Page < 1 || request.Page > 1000000 || request.PageSize is < 1 or > 30)
            throw new ArgumentException("Trang phải từ 1 đến 1.000.000, mỗi trang từ 1 đến 30 bài viết.");
        return reader.ArticlesAsync(request.TenantId, request.Page, request.PageSize, ct);
    }
}
