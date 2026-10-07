using System.Data;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Outcomes;
using BizConnect.B2BNetworking.Application.BusinessCards;
using Microsoft.EntityFrameworkCore;
using Npgsql;
namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class OutcomeAndCardUnitOfWork(B2BNetworkingDbContext db) : IOutcomeUnitOfWork, IBusinessCardUnitOfWork
{
    public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct)
    {
        if (db.ChangeTracker.HasChanges() || db.Database.CurrentTransaction is not null) throw new RequestFailure(409, "OUTCOME_CARD_UNIT_OF_WORK_REQUIRED");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try { var result = await operation(ct); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return result; }
        catch (Exception e) when (IsConflict(e))
        {
            await PostgresFailure.RollbackIfActiveAsync(tx, ct); db.ChangeTracker.Clear();
            var pg = PostgresFailure.Find(e);
            throw new RequestFailure(409, pg?.ConstraintName switch
            {
                "IX_OutcomeConfirmation_ConnectionOutcomeId_CompanyId" => "OUTCOME_CONFIRMATION_CONFLICT",
                "IX_BusinessCard_QrTokenHash" => "BUSINESS_CARD_ISSUANCE_CONFLICT",
                _ => "OUTCOME_CARD_STATE_CONFLICT"
            });
        }
        catch { await PostgresFailure.RollbackIfActiveAsync(tx, ct); db.ChangeTracker.Clear(); throw; }
    }
    private static bool IsConflict(Exception e)
    {
        if (e is DbUpdateConcurrencyException) return true;
        var pg = PostgresFailure.Find(e);
        return pg?.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.UniqueViolation;
    }
}
