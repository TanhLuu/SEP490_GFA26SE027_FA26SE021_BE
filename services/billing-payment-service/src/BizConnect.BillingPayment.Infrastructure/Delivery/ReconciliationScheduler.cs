using BizConnect.BillingPayment.Application.Delivery;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BizConnect.BillingPayment.Infrastructure.Delivery;
public sealed class ReconciliationScheduler(BillingPaymentDbContext db, IScheduledReconciliation reconciliation, TimeProvider clock) : IReconciliationScheduler
{
    public async Task<bool> RunAsync(int intervalSeconds, int lookbackSeconds, CancellationToken ct)
    {
        var window = DeliveryRules.Window(clock.GetUtcNow(), intervalSeconds, lookbackSeconds);
        await using var coordination = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString()) { Pooling = false }.ConnectionString);
        await coordination.OpenAsync(ct);
        // Session lock spans provider HTTP and the algorithm's existing short DB transactions.
        // A deterministic batch ID persists completion/retry across workers and restarts.
        const long lockId = 510506001;
        await using var claim = new NpgsqlCommand("SELECT pg_try_advisory_lock(@id)", coordination);
        claim.Parameters.AddWithValue("id", lockId);
        if (!(bool)(await claim.ExecuteScalarAsync(ct))!) return false;
        try
        {
            // Recover an unfinished scheduled window before advancing. Never take over a manual batch.
            // Bounded inspection; deployments should investigate large OPEN/manual backlogs.
            var pending = await db.Set<ReconciliationBatch>().AsNoTracking().Where(x => x.Status == ReconciliationStatus.OPEN)
                .OrderBy(x => x.CreatedAt).ThenBy(x => x.ReconciliationBatchId).Take(100).ToListAsync(ct);
            var prior = pending.FirstOrDefault(x => x.ReconciliationBatchId == DeliveryRules.ScheduledBatchId(x.PeriodStart,x.PeriodEnd));
            if (prior is not null) window = new(prior.ReconciliationBatchId,prior.PeriodStart,prior.PeriodEnd);
            await reconciliation.RunScheduledAsync(window, ct); return true;
        }
        finally
        {
            // Do not return an advisory-locked connection to the pool even during cancellation.
            await using var unlock = new NpgsqlCommand("SELECT pg_advisory_unlock(@id)", coordination);
            unlock.Parameters.AddWithValue("id", lockId); await unlock.ExecuteScalarAsync(CancellationToken.None);
        }
    }
}
