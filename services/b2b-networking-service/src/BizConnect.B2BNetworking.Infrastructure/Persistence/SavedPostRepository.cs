using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class SavedPostRepository(B2BNetworkingDbContext db) : ISavedPostRepository
{
    private IQueryable<BusinessNeed> Visible(Guid company, DateTimeOffset now) =>
        BusinessNeedRepository.DiscoverableInScopes(db, null, company, now);
    public Task<bool> VisibleAsync(Guid company, Guid post, DateTimeOffset now, CancellationToken ct) =>
        Visible(company, now).AnyAsync(x => x.BusinessNeedId == post, ct);
    public Task<bool> ExistsAsync(Guid account, Guid company, Guid post, CancellationToken ct) =>
        db.SavedPosts.AnyAsync(x => x.AccountId == account && x.CompanyId == company && x.BusinessNeedId == post, ct);
    public Task<SavedPost?> FindAsync(Guid account, Guid company, Guid id, CancellationToken ct) =>
        db.SavedPosts.SingleOrDefaultAsync(x => x.AccountId == account && x.CompanyId == company && x.SavedPostId == id, ct);
    public void Add(SavedPost post) => db.SavedPosts.Add(post);
    public void Remove(SavedPost post) => db.SavedPosts.Remove(post);
    public async Task<PagedResult<SavedPostView>> ListAsync(Guid account, Guid company, DateTimeOffset now, int page, int size, CancellationToken ct, Guid? tenantId = null)
    {
        var visible = BusinessNeedRepository.DiscoverableInScopes(db, tenantId, company, now);
        var query = from saved in db.SavedPosts.AsNoTracking()
                    join post in visible on saved.BusinessNeedId equals post.BusinessNeedId
                    where saved.AccountId == account && saved.CompanyId == company
                    orderby saved.SavedAt descending, saved.SavedPostId
                    select new SavedPostView(saved.SavedPostId, saved.BusinessNeedId, saved.SavedAt, post.Title);
        var count = await query.CountAsync(ct);
        return new(await query.Skip(new Pagination(page, size).Offset).Take(size).ToListAsync(ct), page, size, count);
    }
}
