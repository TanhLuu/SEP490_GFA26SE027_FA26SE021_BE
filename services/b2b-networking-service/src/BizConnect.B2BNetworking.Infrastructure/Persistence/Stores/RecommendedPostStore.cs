using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetRecommendedPosts;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

public sealed class RecommendedPostStore(B2BNetworkingDbContext db, IClock clock) : IRecommendedPostStore
{
    public async Task<PagedResult<RecommendedPostView>> ListAsync(GetRecommendedPostsQuery query, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var visible = BusinessNeedStore.CategoryFilter(BusinessNeedStore.DiscoverableInScopes(db, query.TenantId, query.CompanyId, now), query.ProductCategoryId);
        // The reciprocal post must still support this match, independently of the selected category.
        var visibleEvidence = db.BusinessNeeds.Where(e => e.Status == BusinessNeedStatus.ACTIVE && e.ExpiresAt > now &&
            (e.RequiredUntil == null || e.RequiredUntil > now) && e.Scopes.Any(s => s.TenantId == query.TenantId));
        var posts = from item in db.NeedRecommendationItems.AsNoTracking()
                    join post in visible on item.BusinessNeedId equals post.BusinessNeedId
                    join company in db.Companies.AsNoTracking() on post.CompanyId equals company.CompanyId
                    join set in db.NeedRecommendationSets.AsNoTracking()
                        on new { item.BusinessNeedId, item.TenantId } equals new { set.BusinessNeedId, set.TenantId }
                    where item.CompanyId == query.CompanyId && item.TenantId == query.TenantId && post.CompanyId != query.CompanyId &&
                        set.GeneratedAt != null && set.SubjectVersion == post.Version &&
                        set.CandidateSetVersion != null && (set.CandidateSetVersion.StartsWith(MatchingText.RecommendationVersionPrefix) ||
                            set.CandidateSetVersion.StartsWith(MatchingText.BasicVersionPrefix)) &&
                        (post.RequiredUntil == null || post.RequiredUntil > now) &&
                        visibleEvidence.Any(e => e.BusinessNeedId == item.MatchedPostId && e.Version == item.MatchedPostVersion &&
                            e.CompanyId == query.CompanyId && e.NeedType != post.NeedType)
                    select new { Post = post, CompanyName = company.DisplayName, RecommendedAt = set.GeneratedAt, item.MatchedPostId };
        var total = await posts.CountAsync(ct);
        var items = await posts.OrderByDescending(x => x.RecommendedAt).ThenBy(x => x.Post.BusinessNeedId)
            .Skip(new Pagination(query.Page, query.PageSize).Offset).Take(query.PageSize)
            .Select(x => new RecommendedPostView(x.Post.BusinessNeedId, x.Post.CompanyId, x.CompanyName,
                x.Post.Title, x.Post.Description, x.Post.NeedType.ToString(), x.RecommendedAt,
                x.Post.ProductCategory == null ? null : new Application.Features.ProductCategories.ProductCategorySummary(
                    x.Post.ProductCategory.ProductCategoryId, x.Post.ProductCategory.Code, x.Post.ProductCategory.Name,
                    x.Post.ProductCategory.Parent == null ? null : x.Post.ProductCategory.Parent.Name),
                db.BusinessNeeds.Where(e => e.BusinessNeedId == x.MatchedPostId).Select(e => e.Title).FirstOrDefault(),
                new BusinessNeedTradeDetails(x.Post.Price, x.Post.PriceBasis, x.Post.Quantity, x.Post.UnitId, x.Post.Location,
                    x.Post.RequiredFrom, x.Post.RequiredUntil, x.Post.Specification, x.Post.MinOrderQuantity,
                    x.Post.PackContentQuantity, x.Post.PackContentUnitId),
                x.Post.Unit == null ? null : x.Post.Unit.Name)).ToArrayAsync(ct);
        return new(items, query.Page, query.PageSize, total);
    }
}
