using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetRecommendedPosts;
using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds;

public sealed record RecommendedPostView(Guid BusinessNeedId, Guid CompanyId, string CompanyName,
    string Title, string Description, string NeedType, DateTimeOffset? RecommendedAt,
    ProductCategories.ProductCategorySummary? ProductCategory = null);

public interface IRecommendedPostStore
{
    Task<PagedResult<RecommendedPostView>> ListAsync(GetRecommendedPostsQuery query, CancellationToken ct);
}
