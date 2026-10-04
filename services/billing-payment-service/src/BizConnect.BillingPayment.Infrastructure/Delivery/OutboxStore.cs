using System.Data;
using BizConnect.BillingPayment.Application.Delivery;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Delivery;
public sealed class UnconfiguredEventTransport : IEventTransport
{
    public bool Configured => false;
    public Task<bool> ReadyAsync(CancellationToken ct) => Task.FromResult(false);
    public Task<PublishOutcome> PublishAsync(IntegrationEnvelope envelope, CancellationToken ct) =>
        throw new Application.Configuration.BillingException(503, "BROKER_TRANSPORT_NOT_CONFIGURED");
}
public sealed class OutboxStore(BillingPaymentDbContext db) : IOutboxStore
{
    public async Task<bool> ProcessNextAsync(DateTimeOffset now, Func<OutboxMessage, CancellationToken, Task> operation, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        // Existing LastError stores only safe category/backoff metadata, not a new business column.
        // PostgreSQL18 validates legacy text before casts; a deferred oldest row cannot starve later due rows.
        var rows = await db.OutboxMessages.FromSqlInterpolated($"""
            SELECT * FROM "OutboxMessage"
            WHERE status='PENDING' AND CASE WHEN pg_input_is_valid(last_error,'jsonb')
            THEN CASE WHEN pg_input_is_valid(last_error::jsonb->>'nextAttemptAt','timestamptz')
            THEN (last_error::jsonb->>'nextAttemptAt')::timestamptz <= {now} ELSE TRUE END ELSE TRUE END
            ORDER BY occurred_at,event_id LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct);
        if (rows.Count == 0) return false;
        await operation(rows[0], ct); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return true;
    }
}
