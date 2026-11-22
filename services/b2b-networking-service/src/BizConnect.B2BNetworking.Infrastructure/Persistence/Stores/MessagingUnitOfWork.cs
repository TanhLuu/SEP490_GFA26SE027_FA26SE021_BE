using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using System.Data;
using BizConnect.B2BNetworking.Application.Features.Messaging;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

public sealed class MessagingUnitOfWork(B2BNetworkingDbContext db) : IMessagingUnitOfWork
{
    public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct)
    {
        if (db.ChangeTracker.HasChanges() || db.Database.CurrentTransaction is not null)
            throw new RequestFailure(409, "MESSAGING_UNIT_OF_WORK_REQUIRED");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var result = await operation(ct); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return result;
        }
        catch (Exception e) when (Conflict(e))
        {
            await PostgresFailure.RollbackIfActiveAsync(tx, ct); db.ChangeTracker.Clear();
            var pg = PostgresFailure.Find(e);
            throw new RequestFailure(409, pg?.ConstraintName switch
            {
                "IX_Conversation_ConnectionId" => "CONVERSATION_ALREADY_EXISTS",
                "PK_MessageReceipt" => "MESSAGE_RECEIPT_CONFLICT",
                _ => "MESSAGING_STATE_CONFLICT"
            });
        }
        catch { await PostgresFailure.RollbackIfActiveAsync(tx, ct); db.ChangeTracker.Clear(); throw; }
    }
    private static bool Conflict(Exception e)
    {
        if (e is DbUpdateConcurrencyException) return true;
        var pg = PostgresFailure.Find(e);
        return pg?.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.UniqueViolation;
    }
}
