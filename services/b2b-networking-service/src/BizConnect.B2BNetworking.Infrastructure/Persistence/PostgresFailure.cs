using Npgsql;
using Microsoft.EntityFrameworkCore;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Storage;
[assembly: InternalsVisibleTo("BizConnect.B2BNetworking.UnitTests")]
namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

// Npgsql's execution strategy may wrap DbUpdateException/PostgresException in a transient-failure exception.
internal static class PostgresFailure
{
    // Recommendation subjects/items may be inserted or removed by another sweep.
    // Schema errors and invalid data must propagate instead of looking like a lost race.
    public static bool IsRecommendationRace(DbUpdateException error) =>
        error is DbUpdateConcurrencyException ||
        Find(error)?.SqlState is PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation;

    public static async Task RollbackIfActiveAsync(IDbContextTransaction transaction, CancellationToken ct)
    {
        // Npgsql disposal rolls back pending transactions and safely handles a COMMIT rejected by PostgreSQL.
        // Its Connection can remain non-null after completion, so it cannot be used as an active-state test.
        if (transaction.GetDbTransaction() is NpgsqlTransaction) await transaction.DisposeAsync();
        else await transaction.RollbackAsync(ct);
    }

    public static PostgresException? Find(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
            if (current is PostgresException postgres) return postgres;
        return null;
    }
}
