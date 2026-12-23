using System.Data.Common;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Messaging;
/// <summary>One Billing event is handled by one party at a time: the broker, the retry worker or an operator. The lock belongs
/// to the database session of this context, so it can span several transactions and disappears with a crashed process,
/// leaving the event exactly as it was last saved. Holding it twice in the same context is fine.</summary>
public sealed class BillingInboxLease : IAsyncDisposable
{
    private readonly PlatformTenantDbContext db;
    private readonly string key;
    private BillingInboxLease(PlatformTenantDbContext db, string key) => (this.db, this.key) = (db, key);

    public static async Task<BillingInboxLease> AcquireAsync(PlatformTenantDbContext db, Guid eventId, CancellationToken ct) => (await OpenAsync(db, eventId, true, ct))!;

    /// <summary>Null when somebody else is handling the event right now.</summary>
    public static Task<BillingInboxLease?> TryAcquireAsync(PlatformTenantDbContext db, Guid eventId, CancellationToken ct) => OpenAsync(db, eventId, false, ct);

    private static async Task<BillingInboxLease?> OpenAsync(PlatformTenantDbContext db, Guid eventId, bool wait, CancellationToken ct)
    {
        var key = $"billing-inbox:{eventId:D}";
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            if (!db.Database.IsNpgsql())
                return new(db, key);
            if (wait)
                await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_lock(hashtextextended({key}, 0))", ct);
            else if (!await db.Database.SqlQuery<bool>($"SELECT pg_try_advisory_lock(hashtextextended({key}, 0)) AS \"Value\"").SingleAsync(ct))
            {
                await db.Database.CloseConnectionAsync();
                return null;
            }

            return new(db, key);
        }
        catch
        {
            await db.Database.CloseConnectionAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (db.Database.IsNpgsql())
                await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_unlock(hashtextextended({key}, 0))", CancellationToken.None);
        }
        catch (Exception error) when (error is DbException or InvalidOperationException)
        {
            // The session is gone, and the lock with it.
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
