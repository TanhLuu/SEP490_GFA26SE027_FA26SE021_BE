using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.ProductCategories;
using BizConnect.B2BNetworking.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;
public sealed class ProductCategoryStore(B2BNetworkingDbContext db) : IProductCategoryStore
{
    public async Task<PagedResult<ProductCategoryItem>> ListAsync(string? search, bool? active, Guid? parentId, bool rootsOnly,
        int page, int pageSize, CancellationToken ct)
    {
        var query = db.ProductCategories.AsNoTracking().Include(x => x.Parent).AsQueryable();

        if (parentId.HasValue) query = query.Where(x => x.ParentId == parentId);
        if (rootsOnly) query = query.Where(x => x.ParentId == null);
        if (!string.IsNullOrWhiteSpace(search)) { var term = search.Trim().ToLowerInvariant(); query = query.Where(x => x.Code.ToLower().Contains(term) || x.Name.ToLower().Contains(term)); }
        // Group availability must include children outside the current search and page.
        var activeParents = db.ProductCategories.Where(c => c.IsActive && c.ParentId != null).Select(c => c.ParentId);
        if (active.HasValue)
            query = query.Where(x => (x.IsActive && (x.ParentId == null
                ? activeParents.Contains(x.ProductCategoryId) : x.Parent!.IsActive)) == active.Value);
        var count = await query.CountAsync(ct);
        var items = await query.OrderBy(x => x.Parent == null ? x.SortOrder : x.Parent.SortOrder)
            .ThenBy(x => x.Parent == null ? x.Name : x.Parent.Name)
            .ThenBy(x => x.Parent == null ? x.Code : x.Parent.Code).ThenBy(x => x.ParentId != null)
            .ThenBy(x => x.Name).ThenBy(x => x.Code).Skip(new Pagination(page, pageSize).Offset).Take(pageSize)
            .Select(x => ProductCategoryItem.From(x, x.ParentId == null && activeParents.Contains(x.ProductCategoryId)))
            .ToListAsync(ct);
        return new(items, page, pageSize, count);
    }
    public async Task<IReadOnlyList<ProductCategory>> ActiveTreeAsync(CancellationToken ct) =>
        await db.ProductCategories.AsNoTracking().Where(x => x.IsActive && (x.ParentId == null || x.Parent!.IsActive))
            .OrderBy(x => x.Parent == null ? x.SortOrder : x.Parent.SortOrder)
            .ThenBy(x => x.Parent == null ? x.Name : x.Parent.Name)
            .ThenBy(x => x.Parent == null ? x.Code : x.Parent.Code).ThenBy(x => x.ParentId != null)
            .ThenBy(x => x.Name).ThenBy(x => x.Code).ToArrayAsync(ct);

    public async Task<T> TransactionAsync<T>(Func<Task<T>> action, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            // Serialize tree edits before reading either parent to avoid reciprocal row locks.
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(194732819, 3)", ct);
            var result = await action();
            await transaction.CommitAsync(ct);
            return result;
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }
    public Task<ProductCategory?> FindAsync(Guid id, CancellationToken ct) =>
        db.ProductCategories.SingleOrDefaultAsync(x => x.ProductCategoryId == id, ct);
    public Task<bool> HasChildrenAsync(Guid id, CancellationToken ct, bool activeOnly = false) =>
        db.ProductCategories.AnyAsync(x => x.ParentId == id && (!activeOnly || x.IsActive), ct);
    public Task<bool> IsUsedAsync(Guid id, CancellationToken ct) =>
        db.BusinessNeeds.AnyAsync(x => x.ProductCategoryId == id, ct);
    public Task<bool> HasDuplicateAsync(ProductCategory item, CancellationToken ct)
    {
        var name = item.Name.ToLowerInvariant();
        return db.ProductCategories.AnyAsync(x => x.ProductCategoryId != item.ProductCategoryId &&
            (x.Code == item.Code || x.ParentId == item.ParentId && x.Name.ToLower() == name), ct);
    }
    public void Add(ProductCategory item) => db.ProductCategories.Add(item);
    public void Remove(ProductCategory item) => db.ProductCategories.Remove(item);
    public async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new RequestFailure(409, "PRODUCT_CATEGORY_VERSION_CONFLICT"); }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }) { throw new RequestFailure(409, "PRODUCT_CATEGORY_SAVE_CONFLICT"); }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation }) { throw new RequestFailure(409, "PRODUCT_CATEGORY_IN_USE"); }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.CheckViolation }) { throw new RequestFailure(400, "PRODUCT_CATEGORY_INVALID"); }
    }
}
