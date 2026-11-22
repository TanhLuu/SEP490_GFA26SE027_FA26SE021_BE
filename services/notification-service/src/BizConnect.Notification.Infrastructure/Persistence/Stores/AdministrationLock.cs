using BizConnect.Notification.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.Notification.Infrastructure.Persistence.Stores;

/// <summary>One advisory lock serializes SMTP configuration, template versions and the e-mail delivery claim.</summary>
internal static class AdministrationLock
{
    public static async Task<T> RunAsync<T>(NotificationDbContext db, Func<CancellationToken, Task<T>> work, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(194732816, 1)", ct);
        var result = await work(ct);
        await tx.CommitAsync(ct);
        return result;
    }

    public static async Task SaveAsync(NotificationDbContext db, CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new AdminFault(409, "CONCURRENCY_CONFLICT"); }
    }
}
