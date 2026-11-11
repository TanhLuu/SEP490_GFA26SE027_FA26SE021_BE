using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetRecommendedPosts;
using BizConnect.B2BNetworking.Application.Common;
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
        var visible = BusinessNeedStore.CategoryFilter(BusinessNeedStore.DiscoverableInScopes(db, query.TenantId, query.CompanyId, clock.UtcNow), query.ProductCategoryId);
        var posts = from item in db.NeedRecommendationItems.AsNoTracking()
                    join post in visible on item.BusinessNeedId equals post.BusinessNeedId
                    join company in db.Companies.AsNoTracking() on post.CompanyId equals company.CompanyId
                    join set in db.NeedRecommendationSets.AsNoTracking()
                        on new { item.BusinessNeedId, item.TenantId } equals new { set.BusinessNeedId, set.TenantId }
                    where item.CompanyId == query.CompanyId && item.TenantId == query.TenantId && post.CompanyId != query.CompanyId &&
                        db.Memberships.Any(m => m.CompanyId == query.CompanyId && m.TenantId == query.TenantId && m.Status == "ACTIVE") &&
                        db.Memberships.Any(m => m.CompanyId == post.CompanyId && m.TenantId == query.TenantId && m.Status == "ACTIVE") &&
                        !db.Connections.Any(c => c.Status == ConnectionStatus.BLOCKED &&
                            (c.CompanyAId == post.CompanyId && c.CompanyBId == query.CompanyId || c.CompanyBId == post.CompanyId && c.CompanyAId == query.CompanyId)) &&
                        !db.NeedRecommendationFeedback.Any(f => f.BusinessNeedId == post.BusinessNeedId && f.RecommendedCompanyId == query.CompanyId && f.DismissedAt != null)
                    select new { Post = post, CompanyName = company.DisplayName, RecommendedAt = set.GeneratedAt };
        var total = await posts.CountAsync(ct);
        var items = await posts.OrderByDescending(x => x.RecommendedAt).ThenBy(x => x.Post.BusinessNeedId)
            .Skip(new Pagination(query.Page, query.PageSize).Offset).Take(query.PageSize)
            .Select(x => new RecommendedPostView(x.Post.BusinessNeedId, x.Post.CompanyId, x.CompanyName,
                x.Post.Title, x.Post.Description, x.Post.NeedType.ToString(), x.RecommendedAt,
                x.Post.ProductCategory == null ? null : new Application.Features.ProductCategories.ProductCategorySummary(
                    x.Post.ProductCategory.ProductCategoryId, x.Post.ProductCategory.Code, x.Post.ProductCategory.Name,
                    x.Post.ProductCategory.Parent == null ? null : x.Post.ProductCategory.Parent.Name))).ToArrayAsync(ct);
        return new(items, query.Page, query.PageSize, total);
    }
}
