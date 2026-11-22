using Microsoft.EntityFrameworkCore;

namespace BizConnect.Persistence;

/// <summary>Owned-database initialization metadata; caller holds its seed lock and transaction.</summary>
public static class SystemSeedState
{
    public static async Task<bool> IsCompleteAsync(DbContext db, CancellationToken ct)
    {
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS public."__SystemSeed" (
                singleton boolean PRIMARY KEY CHECK (singleton),
                completed_at timestamp with time zone NOT NULL
            );
            """, ct);
        return await db.Database.SqlQueryRaw<bool>("""
            SELECT EXISTS (SELECT 1 FROM public."__SystemSeed" WHERE singleton) AS "Value"
            """).SingleAsync(ct);
    }

    public static Task CompleteAsync(DbContext db, CancellationToken ct) => db.Database.ExecuteSqlRawAsync("""
        INSERT INTO public."__SystemSeed" (singleton, completed_at) VALUES (TRUE, now())
        ON CONFLICT (singleton) DO NOTHING;
        """, ct);
}
