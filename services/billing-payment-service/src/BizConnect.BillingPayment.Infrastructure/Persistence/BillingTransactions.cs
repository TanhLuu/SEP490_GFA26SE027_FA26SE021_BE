using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.Application.Common;
using System.Buffers.Binary;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BizConnect.BillingPayment.Infrastructure.Persistence;
internal static class BillingTransactions
{
    internal static async Task LockAsync(BillingPaymentDbContext db, string key, CancellationToken ct)
    {
        var id = BinaryPrimitives.ReadInt64BigEndian(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
        // Stable transaction-scoped lock works across instances; no schema/advisory lock table needed.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({id})", ct);
    }

    internal static string TenantKey(Guid tenantId) => "billing-configuration-tenant:" + tenantId.ToString("D");
    internal static async Task<T> RunAsync<T>(BillingPaymentDbContext db, string key, Func<Task<T>> operation, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            await LockAsync(db, key, ct);
            var result = await operation();
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new BillingException(409, "CONCURRENCY_CONFLICT");
        }
        catch (DbUpdateException e)when (e.InnerException is PostgresException p)
        {
            db.ChangeTracker.Clear();
            throw Map(p);
        }
        catch (PostgresException p)
        {
            db.ChangeTracker.Clear();
            throw Map(p);
        }
        catch
        {
            // A later audit save/retry in this scope must not commit mutations from the aborted operation.
            db.ChangeTracker.Clear();
            throw;
        }
    // No automatic business transaction replay.
    }

    private static BillingException Map(PostgresException e) => e.SqlState switch
    {
        PostgresErrorCodes.UniqueViolation => new(409, "UNIQUE_CONFLICT"),
        PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation => new(409, "REFERENCE_CONFLICT"),
        PostgresErrorCodes.CheckViolation or PostgresErrorCodes.StringDataRightTruncation => new(400, "INVALID_REQUEST"),
        PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected => new(409, "CONCURRENCY_CONFLICT"),
        _ => new(503, "DATABASE_UNAVAILABLE")};
}
