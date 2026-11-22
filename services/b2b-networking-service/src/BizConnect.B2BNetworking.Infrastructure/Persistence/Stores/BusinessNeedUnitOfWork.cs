using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using System.Data;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Npgsql;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

public sealed class BusinessNeedUnitOfWork(B2BNetworkingDbContext db) : IBusinessNeedUnitOfWork
{
    public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct)
    {
        if (db.ChangeTracker.HasChanges() || db.Database.CurrentTransaction is not null)
            throw new RequestFailure(409, "NEED_UNIT_OF_WORK_REQUIRED");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        db.ChangeTracker.DeleteOrphansTiming = CascadeTiming.Never;
        try
        {
            var result = await operation(ct);
            // Restrict parent deletion, explicitly delete only scopes removed from the aggregate.
            var trackedNeeds = db.ChangeTracker.Entries<BusinessNeed>().Select(x => x.Entity).ToArray();
            var previousAutoDetect = db.ChangeTracker.AutoDetectChangesEnabled;
            db.ChangeTracker.AutoDetectChangesEnabled = false;
            foreach (var entry in db.ChangeTracker.Entries<BusinessNeedScope>())
            {
                var parent = trackedNeeds.SingleOrDefault(x => x.BusinessNeedId == entry.Entity.BusinessNeedId);
                if (parent is not null && !parent.Scopes.Contains(entry.Entity)) entry.State = EntityState.Deleted;
            }
            db.ChangeTracker.AutoDetectChangesEnabled = previousAutoDetect;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            await PostgresFailure.RollbackIfActiveAsync(transaction, ct);
            db.ChangeTracker.Clear();
            throw new RequestFailure(409, "NEED_VERSION_CONFLICT");
        }
        catch (Exception exception) when (IsConcurrencyConflict(exception))
        {
            await PostgresFailure.RollbackIfActiveAsync(transaction, ct);
            db.ChangeTracker.Clear();
            throw new RequestFailure(409, "NEED_VERSION_CONFLICT");
        }
        catch (Exception exception) when (PostgresFailure.Find(exception) is {SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: "FK_BusinessNeed_MeasurementUnit_UnitId"})
        {
            await PostgresFailure.RollbackIfActiveAsync(transaction, ct);
            db.ChangeTracker.Clear();
            throw new RequestFailure(409, "MEASUREMENT_UNIT_NOT_FOUND");
        }
        catch
        {
            await PostgresFailure.RollbackIfActiveAsync(transaction, ct);
            db.ChangeTracker.Clear();
            throw;
        }
        finally { db.ChangeTracker.DeleteOrphansTiming = CascadeTiming.Immediate; }
    }
    private static bool IsConcurrencyConflict(Exception exception)
    {
        var postgres = PostgresFailure.Find(exception);
        return postgres?.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected;
    }
}
