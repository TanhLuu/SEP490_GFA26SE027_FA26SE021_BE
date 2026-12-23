using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Application.Features.MeasurementUnits;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;
public sealed class MeasurementUnitStore(B2BNetworkingDbContext db) : IMeasurementUnitStore
{
    public async Task<PagedResult<MeasurementUnit>> ListAsync(string? search, bool? active, int page, int pageSize, CancellationToken ct)
    {
        var query = db.MeasurementUnits.AsNoTracking().Include(x => x.BaseUnit).AsQueryable();
        if (active.HasValue) query = query.Where(x => x.IsActive == active);
        if (!string.IsNullOrWhiteSpace(search)) { var term = search.Trim().ToLowerInvariant(); query = query.Where(x => x.Code.ToLower().Contains(term) || x.Name.ToLower().Contains(term)); }
        return new(await query.OrderBy(x => x.Name).ThenBy(x => x.MeasurementUnitId).Skip(new Pagination(page, pageSize).Offset).Take(pageSize).ToListAsync(ct), page, pageSize, await query.CountAsync(ct));
    }
    public async Task<MeasurementUnit> SaveAsync(Guid? id, MeasurementUnitInput input, DateTimeOffset now, CancellationToken ct)
    {
        // Two different rows can otherwise become each other's base in concurrent requests.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(194732819, 2)", ct);
        var item = id.HasValue ? await db.MeasurementUnits.SingleOrDefaultAsync(x => x.MeasurementUnitId == id, ct) ?? throw new RequestFailure(404, "MEASUREMENT_UNIT_NOT_FOUND")
            : MeasurementUnitRules.Create(input.Name, input.IsActive, now, input.BaseUnitId, input.FactorToBase);
        if (id.HasValue) item.Update(input.Name, input.IsActive, input.ExpectedVersion ?? -1, now, input.BaseUnitId, input.FactorToBase); else db.MeasurementUnits.Add(item);
        await ValidateConversionAsync(item, ct);
        await SaveAsync(ct);
        if (item.BaseUnitId is { } baseId) item.BaseUnit = await db.MeasurementUnits.AsNoTracking().SingleAsync(x => x.MeasurementUnitId == baseId, ct);
        await transaction.CommitAsync(ct);
        return item;
    }
    /// <summary>Conversions are one level deep: the base exists and has no base, and a unit that is a base gets none.</summary>
    private async Task ValidateConversionAsync(MeasurementUnit item, CancellationToken ct)
    {
        if (item.BaseUnitId is not { } baseId) return;
        var baseUnit = await db.MeasurementUnits.AsNoTracking().SingleOrDefaultAsync(x => x.MeasurementUnitId == baseId, ct);
        if (baseUnit is null || baseUnit.BaseUnitId is not null ||
            await db.MeasurementUnits.AnyAsync(x => x.BaseUnitId == item.MeasurementUnitId, ct))
            throw new RequestFailure(400, "INVALID_MEASUREMENT_UNIT_CONVERSION");
    }
    public async Task DeleteAsync(Guid id, long version, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(194732819, 2)", ct);
        var item = await db.MeasurementUnits.SingleOrDefaultAsync(x => x.MeasurementUnitId == id, ct) ?? throw new RequestFailure(404, "MEASUREMENT_UNIT_NOT_FOUND");
        if (item.Version != version) throw new RequestFailure(409, "MEASUREMENT_UNIT_VERSION_CONFLICT");
        if (await db.BusinessNeeds.AnyAsync(x => x.UnitId == id || x.PackContentUnitId == id, ct) ||
            await db.MeasurementUnits.AnyAsync(x => x.BaseUnitId == id, ct)) throw new RequestFailure(409, "MEASUREMENT_UNIT_IN_USE");
        db.MeasurementUnits.Remove(item); await SaveAsync(ct);
        await transaction.CommitAsync(ct);
    }
    public async Task<IReadOnlySet<Guid>> BaseUnitIdsAsync(CancellationToken ct) =>
        (await db.MeasurementUnits.AsNoTracking().Where(x => x.BaseUnitId != null).Select(x => x.BaseUnitId!.Value).Distinct().ToListAsync(ct)).ToHashSet();
    private async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new RequestFailure(409, "MEASUREMENT_UNIT_VERSION_CONFLICT"); }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }) { throw new RequestFailure(409, "MEASUREMENT_UNIT_SAVE_CONFLICT"); }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation }) { throw new RequestFailure(409, "MEASUREMENT_UNIT_IN_USE"); }
    }
}
