using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Catalog;
using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class CompanyCatalogStore(B2BNetworkingDbContext db) : ICompanyCatalogStore
{
    public async Task<PagedResult<CatalogItemView>> ListAsync(Guid companyId, bool includeHidden, Pagination page, CancellationToken ct)
    {
        var query = db.Set<CompanyCatalogItem>().AsNoTracking().Where(x => x.CompanyId == companyId);
        if (!includeHidden) query = query.Where(x => x.Status == CatalogItemStatus.ACTIVE);
        var total = await query.CountAsync(ct);
        var rows = await query.Include(x => x.Unit).OrderByDescending(x => x.UpdatedAt).ThenBy(x => x.CatalogItemId)
            .Skip(page.Offset).Take(page.PageSize).ToArrayAsync(ct);
        return new(rows.Select(CatalogItemView.From).ToArray(), page.Page, page.PageSize, total);
    }
    public Task<CompanyCatalogItem?> FindAsync(Guid companyId, Guid itemId, CancellationToken ct) =>
        db.Set<CompanyCatalogItem>().Include(x => x.Unit).SingleOrDefaultAsync(x => x.CompanyId == companyId && x.CatalogItemId == itemId, ct);

    public async Task ValidateUnitAsync(Guid? unitId, Guid? previousUnitId, CancellationToken ct)
    {
        if (unitId is null) return;
        if (!await db.MeasurementUnits.AnyAsync(x => x.MeasurementUnitId == unitId && (x.IsActive || unitId == previousUnitId), ct))
            throw new RequestFailure(422, "MEASUREMENT_UNIT_NOT_AVAILABLE");
    }
    public void Add(CompanyCatalogItem item) => db.Add(item);
    public async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        { db.ChangeTracker.Clear(); throw new RequestFailure(409, "CATALOG_VERSION_CONFLICT"); }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        { db.ChangeTracker.Clear(); throw new RequestFailure(409, "CATALOG_REFERENCE_CHANGED"); }
    }
}
