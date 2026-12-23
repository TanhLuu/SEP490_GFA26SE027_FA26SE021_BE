using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetRecommendedPosts;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Domain.Entities;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds;

/// <param name="MatchedPostTitle">The caller's own post that this one answers.</param>
public sealed record RecommendedPostView(Guid BusinessNeedId, Guid CompanyId, string CompanyName,
    string Title, string Description, string NeedType, DateTimeOffset? RecommendedAt,
    ProductCategories.ProductCategorySummary? ProductCategory = null, string? MatchedPostTitle = null,
    BusinessNeedTradeDetails? Trade = null, string? UnitName = null);

public interface IRecommendedPostStore
{
    Task<PagedResult<RecommendedPostView>> ListAsync(GetRecommendedPostsQuery query, CancellationToken ct);
}
