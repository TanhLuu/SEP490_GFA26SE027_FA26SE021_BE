using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Domain.Content;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence;

public sealed class ContentRepository(CommunityEventDbContext db) : IContentRepository
{
    public Task<ContentCategory?> FindCategoryAsync(Guid tenantId, Guid categoryId, CancellationToken ct) =>
        db.ContentCategories.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.CategoryId == categoryId, ct);

    public Task<bool> CategoryNameExistsAsync(Guid tenantId, string name, Guid? exceptId, CancellationToken ct) =>
        db.ContentCategories.AnyAsync(x => x.TenantId == tenantId && x.Name == name && x.CategoryId != exceptId, ct);

    public async Task<PageResult<CategoryResponse>> CategoriesAsync(Guid tenantId, PageRequest page, CancellationToken ct)
    {
        var query = db.ContentCategories.AsNoTracking().Where(x => x.TenantId == tenantId);
        var count = await query.LongCountAsync(ct);
        var items = await query.OrderBy(x => x.Name).ThenBy(x => x.CategoryId).Skip(page.Offset).Take(page.PageSize)
            .Select(x => new CategoryResponse(x.CategoryId, x.TenantId, x.Name, x.Description, x.Status, x.CreatedAt)).ToListAsync(ct);
        return new(items, count, page.Page, page.PageSize);
    }

    public void Add(ContentCategory category) => db.ContentCategories.Add(category);
    public void Add(Article article) => db.Articles.Add(article);
    public void ExpectVersion(Article article, long version)
    {
        var property = db.Entry(article).Property(x => x.Version);
        property.OriginalValue = version;
        // Child-only/no-op edits still contend on the aggregate version.
        property.IsModified = true;
    }

    public Task<Article?> FindArticleAsync(Guid tenantId, Guid articleId, CancellationToken ct) =>
        db.Articles.AsSplitQuery().Include(x => x.Category).Include(x => x.Audiences).Include(x => x.Media)
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.ArticleId == articleId, ct);

    private IQueryable<Article> Filter(Guid tenantId, ContentQuery filter)
    {
        var query = db.Articles.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (filter.Status is not null) query = query.Where(x => x.Status == filter.Status);
        if (filter.Visibility is not null) query = query.Where(x => x.Visibility == filter.Visibility);
        if (filter.CategoryId is not null) query = query.Where(x => x.CategoryId == filter.CategoryId);
        if (filter.PublishedFrom is not null) query = query.Where(x => x.PublishedAt >= filter.PublishedFrom);
        if (filter.PublishedTo is not null) query = query.Where(x => x.PublishedAt <= filter.PublishedTo);
        return query;
    }

    public Task<bool> NeedsReaderVerificationAsync(Guid tenantId, Guid accountId, ContentQuery filter, CancellationToken ct) =>
        Filter(tenantId, filter).AnyAsync(x => x.Status == "PUBLISHED" &&
            (x.Visibility == "MEMBERS_ONLY" || (x.Visibility == "TARGETED" &&
             !x.Audiences.Any(a => a.AudienceType == "ACCOUNT" && a.AudienceId == accountId) &&
             x.Audiences.Any(a => a.AudienceType != "ACCOUNT"))), ct);

    public async Task<PageResult<ArticleSummary>> ArticlesAsync(Guid tenantId, ContentQuery filter, PageRequest page,
        ContentReaderContext? reader, CancellationToken ct)
    {
        var query = Filter(tenantId, filter);
        if (reader is not null)
        {
            if (reader.ActiveMembership && !reader.OrganizationUnitsVerified && await query.AnyAsync(x =>
                x.Status == "PUBLISHED" && x.Visibility == "TARGETED" &&
                x.Audiences.Any(a => a.AudienceType == "ORGANIZATION_UNIT"), ct))
                throw new ExternalDependencyUnavailableException();
            var tierIds = reader.MembershipTierIds.ToArray();
            var unitIds = reader.OrganizationUnitIds.ToArray();
            query = query.Where(x => x.Status == "PUBLISHED" && x.TenantId == reader.TenantId &&
                (x.Visibility == "PUBLIC" || (x.Visibility == "MEMBERS_ONLY" && reader.ActiveMembership) ||
                 (x.Visibility == "TARGETED" && x.Audiences.Any(a =>
                     (a.AudienceType == "ACCOUNT" && a.AudienceId == reader.AccountId) ||
                     (a.AudienceType == "COMPANY" && reader.CompanyUsable && reader.ActiveMembership && a.AudienceId == reader.CompanyId) ||
                     (a.AudienceType == "MEMBERSHIP_TIER" && reader.ActiveMembership && tierIds.Contains(a.AudienceId)) ||
                     (a.AudienceType == "ORGANIZATION_UNIT" && reader.ActiveMembership && unitIds.Contains(a.AudienceId))))));
        }
        // Eligibility is part of the SQL predicate before COUNT/OFFSET/LIMIT, never post-page filtering.
        var count = await query.LongCountAsync(ct);
        var items = await query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.ArticleId)
            .Skip(page.Offset).Take(page.PageSize)
            .Select(x => new ArticleSummary(x.ArticleId, x.TenantId, x.CategoryId, x.Category == null ? null : x.Category.Name,
                x.Title, x.Summary, x.Status, x.Visibility, x.PublishedAt, x.CreatedAt, x.Version)).ToListAsync(ct);
        return new(items, count, page.Page, page.PageSize);
    }
}
