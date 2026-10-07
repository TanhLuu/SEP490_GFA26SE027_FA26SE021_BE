using System.Data;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Opportunities;
using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Npgsql;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class OpportunityUnitOfWork(B2BNetworkingDbContext db) : IOpportunityUnitOfWork
{
    public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct)
    {
        if (db.ChangeTracker.HasChanges() || db.Database.CurrentTransaction is not null)
            throw new RequestFailure(409, "OPPORTUNITY_UNIT_OF_WORK_REQUIRED");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var orphanTiming = db.ChangeTracker.DeleteOrphansTiming;
        var autoDetect = db.ChangeTracker.AutoDetectChangesEnabled;
        db.ChangeTracker.DeleteOrphansTiming = CascadeTiming.Never;
        try
        {
            var result = await operation(ct);
            db.ChangeTracker.AutoDetectChangesEnabled = false;
            var existingRequirements = db.ChangeTracker.Entries<TradeOpportunityRequirement>()
                .Select(x => x.Entity.RequirementId).ToHashSet();
            db.ChangeTracker.AutoDetectChangesEnabled = autoDetect;
            var parents = db.ChangeTracker.Entries<TradeOpportunity>().Select(x => x.Entity).ToDictionary(x => x.TradeOpportunityId);
            db.ChangeTracker.AutoDetectChangesEnabled = false;
            foreach (var child in db.ChangeTracker.Entries<TradeOpportunityRequirement>())
                if (parents.TryGetValue(child.Entity.TradeOpportunityId, out var parent) && !parent.Requirements.Contains(child.Entity))
                    child.State = EntityState.Deleted;
                else if (!existingRequirements.Contains(child.Entity.RequirementId))
                    child.State = EntityState.Added;
            db.ChangeTracker.AutoDetectChangesEnabled = autoDetect;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (Exception exception) when (Conflict(exception))
        {
            await transaction.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            var postgres = exception as PostgresException ?? exception.InnerException as PostgresException;
            var code = postgres?.ConstraintName switch
            {
                "IX_OpportunityInvitation_TradeOpportunityId_CompanyId" => "DUPLICATE_OPPORTUNITY_INVITATION",
                "IX_SavedOpportunity_AccountId_CompanyId_ObjectType_ObjectId" => "DUPLICATE_SAVED_OPPORTUNITY",
                _ => "OPPORTUNITY_STATE_CONFLICT"
            };
            throw new RequestFailure(409, code);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            throw;
        }
        finally
        {
            db.ChangeTracker.DeleteOrphansTiming = orphanTiming;
            db.ChangeTracker.AutoDetectChangesEnabled = autoDetect;
        }
    }
    private static bool Conflict(Exception exception)
    {
        if (exception is DbUpdateConcurrencyException) return true;
        var postgres = exception as PostgresException ?? exception.InnerException as PostgresException;
        return postgres?.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.UniqueViolation;
    }
}
