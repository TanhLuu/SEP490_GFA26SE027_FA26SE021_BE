using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.ProductCategories;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;
public sealed class ProductCategoryStore(B2BNetworkingDbContext db) : IProductCategoryStore
{
    public async Task<PagedResult<ProductCategory>> ListAsync(string? search, bool? active, Guid? parentId, bool rootsOnly,
        int page, int pageSize, CancellationToken ct)
    {
        var query = db.ProductCategories.AsNoTracking().Include(x => x.Parent).AsQueryable();
        if (active.HasValue) query = query.Where(x => x.IsActive == active);
        if (parentId.HasValue) query = query.Where(x => x.ParentId == parentId);
        if (rootsOnly) query = query.Where(x => x.ParentId == null);
        if (!string.IsNullOrWhiteSpace(search)) { var term = search.Trim().ToLowerInvariant(); query = query.Where(x => x.Code.ToLower().Contains(term) || x.Name.ToLower().Contains(term)); }
        var count = await query.CountAsync(ct);
        var items = await query.OrderBy(x => x.Parent == null ? x.SortOrder : x.Parent.SortOrder)
            .ThenBy(x => x.Parent == null ? x.Name : x.Parent.Name)
            .ThenBy(x => x.Parent == null ? x.Code : x.Parent.Code).ThenBy(x => x.ParentId != null)
            .ThenBy(x => x.Name).ThenBy(x => x.Code).Skip(new Pagination(page, pageSize).Offset).Take(pageSize).ToListAsync(ct);
        return new(items, page, pageSize, count);
    }
    public async Task<IReadOnlyList<ProductCategory>> ActiveTreeAsync(CancellationToken ct) =>
        await db.ProductCategories.AsNoTracking().Where(x => x.IsActive && (x.ParentId == null || x.Parent!.IsActive))
            .OrderBy(x => x.Parent == null ? x.SortOrder : x.Parent.SortOrder)
            .ThenBy(x => x.Parent == null ? x.Name : x.Parent.Name)
            .ThenBy(x => x.Parent == null ? x.Code : x.Parent.Code).ThenBy(x => x.ParentId != null)
            .ThenBy(x => x.Name).ThenBy(x => x.Code).ToArrayAsync(ct);

    public async Task<ProductCategory> SaveAsync(Guid? id, ProductCategoryInput input, DateTimeOffset now, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var item = id.HasValue ? await db.ProductCategories.SingleOrDefaultAsync(x => x.ProductCategoryId == id, ct)
            ?? throw new RequestFailure(404, "PRODUCT_CATEGORY_NOT_FOUND")
            : ProductCategoryRules.Create(input.Code, input.Name, input.ParentId, input.SortOrder, input.IsActive, now);
        // A used leaf cannot become a group: existing posts must continue to point at a leaf (Q1).
        if (id.HasValue && item.ParentId is not null && input.ParentId is null &&
            await db.BusinessNeeds.AnyAsync(x => x.ProductCategoryId == id, ct))
            throw new RequestFailure(409, "PRODUCT_CATEGORY_IN_USE");
        if (id.HasValue) item.Update(input.Code, input.Name, input.ParentId, input.SortOrder, input.IsActive, input.ExpectedVersion ?? -1, now);
        item.Parent = item.ParentId is { } parentId
            ? await db.ProductCategories.SingleOrDefaultAsync(x => x.ProductCategoryId == parentId, ct) : null;
        ProductCategoryRules.ValidateParent(item, item.Parent,
            id.HasValue && await db.ProductCategories.AnyAsync(x => x.ParentId == id, ct));
        var name = item.Name.ToLowerInvariant();
        if (await db.ProductCategories.AnyAsync(x => x.ProductCategoryId != item.ProductCategoryId &&
            (x.Code == item.Code || x.ParentId == item.ParentId && x.Name.ToLower() == name), ct))
            throw new RequestFailure(409, "PRODUCT_CATEGORY_SAVE_CONFLICT");
        if (!id.HasValue) db.ProductCategories.Add(item);
        await SaveAsync(ct); await transaction.CommitAsync(ct); return item;
    }
    public async Task DeleteAsync(Guid id, long version, CancellationToken ct)
    {
        var item = await db.ProductCategories.SingleOrDefaultAsync(x => x.ProductCategoryId == id, ct)
            ?? throw new RequestFailure(404, "PRODUCT_CATEGORY_NOT_FOUND");
        if (item.Version != version) throw new RequestFailure(409, "PRODUCT_CATEGORY_VERSION_CONFLICT");
        if (await db.ProductCategories.AnyAsync(x => x.ParentId == id, ct) ||
            await db.BusinessNeeds.AnyAsync(x => x.ProductCategoryId == id, ct)) throw new RequestFailure(409, "PRODUCT_CATEGORY_IN_USE");
        db.ProductCategories.Remove(item); await SaveAsync(ct);
    }
    private async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new RequestFailure(409, "PRODUCT_CATEGORY_VERSION_CONFLICT"); }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }) { throw new RequestFailure(409, "PRODUCT_CATEGORY_SAVE_CONFLICT"); }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation }) { throw new RequestFailure(409, "PRODUCT_CATEGORY_IN_USE"); }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.CheckViolation }) { throw new RequestFailure(400, "PRODUCT_CATEGORY_INVALID"); }
    }
}
