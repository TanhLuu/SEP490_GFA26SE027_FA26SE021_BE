using System.Data;
using System.Linq.Expressions;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Infrastructure.External;
namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
/// <summary>Data access for company-membership. With per-association schemas (Isolated storage) it also resolves which
/// association a request touches when the route names none (company-wide business routes, service work):
/// a lookup by key finds the owning schema and keeps it for the rest of the request, lists span the schemas of the
/// company they ask for (<see cref="CompanyTenants"/>) or, when they name none, every READY schema,
/// and writes always run in the owner's schema. Once a request belongs to an association it stays there (other
/// associations' rows are not visible to it), and new rows for a different association are refused.</summary>
public sealed class CompanyStore(CompanyMembershipDbContext db, TenantFanOut? fanOut = null) : ICompanyDataStore, ICompanyQueryStore
{
    private Guid? _owner;
    internal Guid? Owner => _owner;
    internal static bool Association(Type type) => !CompanyMembershipDbContext.SharedEntities.Contains(type);
    internal static bool Association<T>() => Association(typeof(T));
    /// <summary>No association scope yet: association tables are unreachable until one is chosen.</summary>
    internal bool Unscoped => fanOut is not null && TenantData.Current.TenantId is null;

    internal void Own(Guid tenant)
    {
        if (_owner is { } owner && owner != tenant)
            throw new InvalidOperationException("A request cannot span associations.");
        _owner = tenant;
    }

    internal async Task<T> InOwner<T>(Func<Task<T>> operation)
    {
        if (!Unscoped || _owner is not { } owner)
            return await operation();
        using (TenantData.ForTenant(owner))
            return await operation();
    }

    internal async Task<T> InTenant<T>(Guid tenant, Func<Task<T>> operation)
    {
        if (!Unscoped)
            return await operation();
        Own(tenant);
        using (TenantData.ForTenant(tenant))
            return await operation();
    }

    private TenantFanOut Associations => fanOut ?? throw new InvalidOperationException("Association storage is not configured.");
    internal Task<IReadOnlyList<Guid>> TenantsAsync(CancellationToken ct) => Associations.ReadyTenantsAsync(ct);
    /// <summary>The associations holding rows of any of these companies.</summary>
    internal Task<IReadOnlyList<Guid>> TenantsAsync(IReadOnlyCollection<Guid> companies, CancellationToken ct) => Associations.ReadyTenantsAsync(CompanyTenants.Index, companies, ct);
    /// <summary>The associations an unscoped read has to visit: those of the company it asks for, otherwise all.</summary>
    private Task<IReadOnlyList<Guid>> TenantsAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) =>
        CompanyTenants.CompanyOf(predicate) is { } company ? TenantsAsync([company], ct) : TenantsAsync(ct);
    // PostgreSQL orders uuid by its canonical bytes, which is the ordinal order of the canonical text.
    internal static string Key(Guid value) => value.ToString("D");
    public async Task<long> CountAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct)
        where T : class
    {
        if (!Association<T>() || !Unscoped || _owner is not null)
            return await InOwner(() => db.Set<T>().LongCountAsync(predicate, ct));
        long total = 0;
        foreach (var tenant in await TenantsAsync(predicate, ct))
            using (TenantData.ForTenant(tenant))
                total += await db.Set<T>().LongCountAsync(predicate, ct);
        return total;
    }

    public async Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> operation, CancellationToken ct)
    {
        // Database-scoped serialization, never a process-local lock. READ COMMITTED gives
        // duplicate consumers a fresh snapshot AFTER the first transaction commits.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            var lockKey = System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(key.ToByteArray());
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({lockKey})", ct);
            var result = await operation();
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BusinessException(409, "CONCURRENCY_CONFLICT");
        }
        catch (DbUpdateException exception)when (exception.InnerException is PostgresException postgres)
        {
            throw Map(postgres);
        }
        catch (PostgresException postgres)
        {
            throw Map(postgres);
        }
    }

    public async Task<T?> FindAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct)
        where T : class
    {
        if (Association<T>() && !await LocateAsync(predicate, ct))
            return null;
        return await InOwner(() => db.Set<T>().SingleOrDefaultAsync(predicate, ct));
    }

    public Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct)
        where T : class => ListAsync(predicate, () => TenantsAsync(predicate, ct), ct);
    public Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> predicate, IReadOnlyCollection<Guid> tenants, CancellationToken ct)
        where T : class => ListAsync(predicate, () => Task.FromResult<IReadOnlyList<Guid>>(tenants.Distinct().Order().ToArray()), ct);
    private async Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> predicate, Func<Task<IReadOnlyList<Guid>>> tenants, CancellationToken ct)
        where T : class
    {
        if (!Association<T>() || !Unscoped || _owner is not null)
            return await InOwner(async () => (IReadOnlyList<T>)await db.Set<T>().AsNoTracking().Where(predicate).ToArrayAsync(ct));
        var rows = new List<T>();
        foreach (var tenant in await tenants())
            using (TenantData.ForTenant(tenant))
                rows.AddRange(await db.Set<T>().AsNoTracking().Where(predicate).ToArrayAsync(ct));
        return rows;
    }

    public async Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> predicate, Expression<Func<T, Guid>> order, int page, int size, CancellationToken ct)
        where T : class
    {
        Rules.Page(page, size);
        if (!Association<T>() || !Unscoped || _owner is not null)
            return await InOwner(async () =>
            {
                var query = db.Set<T>().AsNoTracking().Where(predicate);
                return new MembershipPage<T>(await query.OrderBy(order).Skip((page - 1) * size).Take(size).ToArrayAsync(ct), page, size, await query.CountAsync(ct));
            });
        // The first page * size rows of every association contain the requested page of the merged order.
        var key = order.Compile();
        var rows = new List<T>();
        var total = 0;
        foreach (var tenant in await TenantsAsync(predicate, ct))
            using (TenantData.ForTenant(tenant))
            {
                var query = db.Set<T>().AsNoTracking().Where(predicate);
                rows.AddRange(await query.OrderBy(order).Take(page * size).ToArrayAsync(ct));
                total += await query.CountAsync(ct);
            }

        return new(rows.OrderBy(x => Key(key(x)), StringComparer.Ordinal).Skip((page - 1) * size).Take(size).ToArray(), page, size, total);
    }

    public void Add<T>(T entity)
        where T : class => db.Add(entity);
    public void Remove<T>(T entity)
        where T : class => db.Remove(entity);
    public void Forget() => db.ChangeTracker.Clear();
    public void Touch(IVersionedEntity entity) => db.Entry(entity).Property(nameof(IVersionedEntity.Version)).IsModified = true;
    public async Task SaveAsync(CancellationToken ct)
    {
        ResolveWriteOwner();
        await InOwner(() => db.SaveChangesAsync(ct));
    }

    /// <summary>Pending association writes run in their association's schema: the one already resolved, or the tenant of
    /// the new rows. Writes that would land in two associations are refused rather than split.</summary>
    private void ResolveWriteOwner()
    {
        if (!Unscoped)
            return;
        var pending = db.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted && Association(e.Metadata.ClrType)).ToArray();
        if (pending.Length == 0)
            return;
        foreach (var entry in pending.Where(e => e.State == EntityState.Added))
            if (entry.Metadata.FindProperty("TenantId")is not null && entry.Property("TenantId").CurrentValue is Guid tenant && tenant != Guid.Empty)
                Own(tenant);
        if (_owner is null)
            throw new InvalidOperationException("Association writes require a resolved association.");
    }

    public async Task<T> TransactionAsync<T>(Func<Task<T>> operation, CancellationToken ct)
    {
        // Repeatable read also keeps public projections in one visibility snapshot.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        try
        {
            var result = await operation();
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BusinessException(409, "CONCURRENCY_CONFLICT");
        }
        catch (DbUpdateException exception)when (exception.InnerException is PostgresException postgres)
        {
            throw Map(postgres);
        }
        // Npgsql's default execution strategy wraps transient serialization/deadlock failures.
        // Return a conflict; never automatically replay an approval/business transaction.
        catch (InvalidOperationException exception)when ((exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected }) || (exception.InnerException is DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected } }))
        {
            throw new BusinessException(409, "CONCURRENCY_CONFLICT");
        }
        catch (PostgresException postgres)
        {
            throw Map(postgres);
        }
    }

    internal static BusinessException Map(PostgresException error) => error.SqlState switch
    {
        PostgresErrorCodes.UniqueViolation when error.ConstraintName == BusinessRegistrationConfiguration.ApplicantAccountIndex => new(409, "REGISTRATION_ALREADY_EXISTS"),
        PostgresErrorCodes.UniqueViolation when error.ConstraintName == CompanyConfiguration.TaxIdUniqueIndex => new(409, "COMPANY_TAX_ID_IN_USE"),
        PostgresErrorCodes.UniqueViolation when error.ConstraintName == CompanyVerificationCaseConfiguration.OpenCaseIndex => new(409, "VERIFICATION_CASE_ALREADY_OPEN"),
        PostgresErrorCodes.UniqueViolation => new(409, "UNIQUE_CONFLICT"),
        PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected => new(409, "CONCURRENCY_CONFLICT"),
        PostgresErrorCodes.ForeignKeyViolation => new(409, "REFERENCE_CONFLICT"),
        PostgresErrorCodes.CheckViolation or PostgresErrorCodes.StringDataRightTruncation => new(400, "INVALID_REQUEST"),
        _ => new(503, "DATABASE_UNAVAILABLE")};
    /// <summary>Finds the association schema holding a matching row and keeps it as this request's owner.</summary>
    internal async Task<bool> LocateAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct)
        where T : class
    {
        if (!Unscoped || _owner is not null)
            return true;
        foreach (var tenant in await TenantsAsync(predicate, ct))
            using (TenantData.ForTenant(tenant))
                if (await db.Set<T>().AnyAsync(predicate, ct))
                {
                    Own(tenant);
                    return true;
                }

        return false;
    }
}
